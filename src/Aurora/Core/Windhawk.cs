using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using Microsoft.Win32;

namespace Aurora.Core;

/// <summary>
/// Ponte com o Windhawk (extensões "Windows 11 Taskbar Styler" e "Windows 11 Start Menu Styler").
/// A Aurora não coloca código em nenhum processo: quem faz isso é o Windhawk.
/// A Aurora só escolhe qual visual cada extensão usa. Essa configuração fica numa área
/// protegida do Windows, por isso o Windows pede permissão (tela do "Sim/Não") ao trocar.
/// </summary>
public static class Windhawk
{
    public const string TaskbarMod = "windows-11-taskbar-styler";
    public const string StartMod = "windows-11-start-menu-styler";
    public static readonly string[] Mods = [TaskbarMod, StartMod];

    const string ModsKey = @"SOFTWARE\Windhawk\Engine\Mods\";

    /// <summary>Só aceita nomes simples de visual (letras, números, espaço, _ - &amp;), nunca outro tipo de texto.</summary>
    public static bool IsValidName(string theme) =>
        theme.Length <= 80 && theme.Trim() == theme && theme.All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-' or '&' or ' ');

    /// <summary>Um visual oferecido pela extensão: o nome interno e o nome que aparece na tela.</summary>
    public sealed record Theme(string Key, string Label)
    {
        public override string ToString() => Label;
    }

    /// <summary>Lê a lista de visuais direto do código da extensão instalada (parte "theme" → "$options").</summary>
    public static List<Theme> ListThemes(string mod)
    {
        var list = new List<Theme>();
        var src = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            "Windhawk", "ModsSource", mod + ".wh.cpp");
        if (!File.Exists(src)) return list;
        bool inTheme = false, inOptions = false;
        string? pendingKey = null;
        foreach (var line in File.ReadLines(src))
        {
            if (!inTheme) { if (line.StartsWith("- theme:")) inTheme = true; continue; }
            if (!inOptions) { if (line.Trim() == "$options:") inOptions = true; else if (line.StartsWith("- ")) break; continue; }
            if (pendingKey != null) { list.Add(new Theme(pendingKey, line.Trim())); pendingKey = null; continue; }
            if (!line.StartsWith("  - ")) break;
            var body = line[4..];
            int colon = body.StartsWith('"') ? body.IndexOf(':', body.IndexOf('"', 1)) : body.IndexOf(':');
            if (colon < 0) continue;
            var key = body[..colon].Trim().Trim('"');
            var label = body[(colon + 1)..].Trim();
            if (!IsValidName(key)) continue;
            if (label == ">-") pendingKey = key;
            else list.Add(new Theme(key, label));
        }
        return list;
    }

    static string ExePath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Windhawk", "windhawk.exe");

    public static bool IsInstalled => File.Exists(ExePath);

    public static bool ModInstalled(string mod)
    {
        using var k = Registry.LocalMachine.OpenSubKey(ModsKey + mod);
        return k != null;
    }

    public static bool ModEnabled(string mod)
    {
        using var k = Registry.LocalMachine.OpenSubKey(ModsKey + mod);
        return k != null && (k.GetValue("Disabled") is not int d || d == 0);
    }

    /// <summary>Visual ligado agora. Se for um tema da Aurora, devolve o nome dele (ex.: Aurora_Ilha).</summary>
    public static string? CurrentTheme(string mod)
    {
        using var k = Registry.LocalMachine.OpenSubKey(ModsKey + mod + @"\Settings");
        if (k?.GetValue(AuroraThemes.Marker) is string aurora && AuroraThemes.IsAurora(aurora)) return aurora;
        return k?.GetValue("theme") as string;
    }

    /// <summary>
    /// Pede ao Windows permissão uma única vez e troca o visual de uma ou mais extensões.
    /// Devolve false se a pessoa disser "Não" ou se algo falhar.
    /// </summary>
    public static bool RequestThemes(IReadOnlyDictionary<string, string> themes) => PedirTemas(themes) == null;

    /// <summary>O mesmo, mas devolve o motivo quando não dá certo (null = deu certo).</summary>
    public static string? PedirTemas(IReadOnlyDictionary<string, string> themes)
    {
        if (themes.Count == 0) return null;
        var psi = new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = true, Verb = "runas" };
        psi.ArgumentList.Add("--windhawk");
        foreach (var (mod, theme) in themes)
        {
            if (!Mods.Contains(mod) || !IsValidName(theme)) return "nome de visual desconhecido";
            psi.ArgumentList.Add($"{mod}={theme}");
        }
        try
        {
            using var p = Process.Start(psi);
            if (!p!.WaitForExit(30_000)) return "demorou demais para responder";
            return p.ExitCode switch
            {
                0 => null,
                3 => "a extensão do Windhawk não está instalada",
                4 => "o arquivo desse visual não foi encontrado",
                _ => "o Windhawk não aceitou a mudança",
            };
        }
        catch (Win32Exception) { return "a permissão foi negada"; } // clicou em "Não" na tela de permissão
    }

    /// <summary>
    /// Roda só no modo com permissão de administrador. Grava o nome de um visual nas duas extensões
    /// conhecidas. Um tema da Aurora também grava os estilos dele, lidos da pasta Temas\Barra ou Temas\Iniciar.
    /// </summary>
    public static int ApplyElevated(IEnumerable<string> args)
    {
        try
        {
            // Sem o serviço do Windhawk ligado nada muda na tela, então aproveita a mesma permissão para ligar.
            if (!WindhawkServico.Rodando) WindhawkServico.LigarElevado();
            foreach (var arg in args)
            {
                var parts = arg.Split('=', 2);
                if (parts.Length != 2 || !Mods.Contains(parts[0]) || !IsValidName(parts[1])) return 2;
                using var mod = Registry.LocalMachine.OpenSubKey(ModsKey + parts[0], true);
                using var settings = Registry.LocalMachine.OpenSubKey(ModsKey + parts[0] + @"\Settings", true);
                if (mod == null || settings == null) return 3;
                if (AuroraThemes.IsAurora(parts[1]))
                {
                    if (AuroraThemes.Load(parts[0], parts[1]) is not { } aurora) return 4;
                    AuroraThemes.Write(settings, parts[0], aurora);
                }
                else
                {
                    AuroraThemes.Remove(settings, parts[0]); // volta os estilos de antes, se havia tema da Aurora
                    settings.SetValue("theme", parts[1], RegistryValueKind.String);
                }
                // Extensão desligada no Windhawk não mostra nada: quem escolhe um visual quer ver ele.
                if (parts[1] != "" && mod.GetValue("Disabled") is int and not 0) mod.SetValue("Disabled", 0, RegistryValueKind.DWord);
                // O Windhawk vê esse horário mudar e recarrega o visual na hora.
                mod.SetValue("SettingsChangeTime", (int)DateTimeOffset.UtcNow.ToUnixTimeSeconds(), RegistryValueKind.DWord);
            }
            return 0;
        }
        catch (Exception) { return 1; }
    }
}
