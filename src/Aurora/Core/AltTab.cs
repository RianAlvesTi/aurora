using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace Aurora.Core;

/// <summary>
/// O ajudante da Aurora (AuroraAjudante.exe, na mesma pasta): um programa pequeno que fica ligado só
/// quando alguma parte dele está em uso: o Alt+Tab, a busca rápida e/ou o tema claro/escuro por horário.
/// Ligado = abre junto com o Windows (entrada "Aurora" em Inicializar do usuário).
/// As escolhas ficam em HKCU\Software\Aurora e o ajudante relê quando o painel avisa.
/// </summary>
public static class Ajudante
{
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string RunName = "Aurora";
    const string OldRunName = "Aurora Alt+Tab";     // nome usado na v0.3.0
    public const string ConfigKey = @"Software\Aurora";
    const uint MsgReload = 0x8000 + 20;              // o mesmo número do ajudante

    public static string HelperPath => Path.Combine(AppContext.BaseDirectory, "AuroraAjudante.exe");
    public static bool Available => File.Exists(HelperPath);
    public static bool Running => FindWindowW("AuroraAjudante", null) != 0;

    public static bool AltTabOn => Flag("AltTab") ?? HasRun(OldRunName) || HasRun(RunName);
    public static bool TemaOn => Flag("TemaAuto") ?? false;
    public static bool BuscaOn => Flag("Busca") ?? false;

    public static string? GetText(string name)
    {
        using var k = Registry.CurrentUser.OpenSubKey(ConfigKey);
        return k?.GetValue(name) as string;
    }

    public static void SetText(string name, string value)
    {
        using var k = Registry.CurrentUser.CreateSubKey(ConfigKey);
        k.SetValue(name, value);
    }

    /// <summary>Liga ou desliga uma parte e deixa o ajudante do jeito certo. Devolve um texto se algo falhou.</summary>
    public static string? Set(bool? altTab = null, bool? tema = null, bool? busca = null)
    {
        try
        {
            bool a = altTab ?? AltTabOn, t = tema ?? TemaOn, b = busca ?? BuscaOn;
            using (var k = Registry.CurrentUser.CreateSubKey(ConfigKey))
            {
                k.SetValue("AltTab", a ? 1 : 0, RegistryValueKind.DWord);
                k.SetValue("TemaAuto", t ? 1 : 0, RegistryValueKind.DWord);
                k.SetValue("Busca", b ? 1 : 0, RegistryValueKind.DWord);
            }
            using (var run = Registry.CurrentUser.CreateSubKey(RunKey))
            {
                run.DeleteValue(OldRunName, false);
                if (a || t || b) run.SetValue(RunName, $"\"{HelperPath}\"");
                else run.DeleteValue(RunName, false);
            }
            Notify();
            return null;
        }
        catch (Exception ex) { return "ajudante da Aurora (" + ex.Message + ")"; }
    }

    /// <summary>Avisa o ajudante que algo mudou (ou abre ele, se precisar e não estiver aberto).</summary>
    public static void Notify()
    {
        var h = FindWindowW("AuroraAjudante", null);
        if (h != 0) PostMessageW(h, MsgReload, 0, 0);
        else if ((AltTabOn || TemaOn || BuscaOn) && Available)
            Process.Start(new ProcessStartInfo(HelperPath) { UseShellExecute = false })?.Dispose();
    }

    /// <summary>
    /// A aurora animada (papel de parede) saiu da Aurora na v0.8.2. Quem usava fica sem nada sobrando: apaga as escolhas dela
    /// e, se o ajudante só estava ligado por causa dela, ele deixa de abrir com o Windows.
    /// </summary>
    public static void LimparPapelAnimado()
    {
        try
        {
            using var k = Registry.CurrentUser.OpenSubKey(ConfigKey, true);
            if (k == null || k.GetValue("PapelAnimado") == null && k.GetValue("PapelVelocidade") == null) return;
            bool usado = AltTabOn || TemaOn || BuscaOn;
            k.DeleteValue("PapelAnimado", false);
            k.DeleteValue("PapelVelocidade", false);
            if (!usado)
            {
                using var run = Registry.CurrentUser.OpenSubKey(RunKey, true);
                run?.DeleteValue(RunName, false);
            }
            if (Running) Notify(); // sem mais nada ligado, ele fecha sozinho
        }
        catch (Exception) { }
    }

    /// <summary>Usado pelo "Desfazer tudo": desliga tudo e apaga as preferências do ajudante.</summary>
    public static string? RestoreOriginal()
    {
        var problem = Set(false, false, false);
        try
        {
            using var k = Registry.CurrentUser.OpenSubKey(ConfigKey, true);
            foreach (var n in new[] { "AltTab", "PapelAnimado", "AltTabEstilo", "AltTabFundo", "PapelVelocidade",
                "TemaAuto", "TemaClaroAs", "TemaEscuroAs", "PapelDia", "PapelNoite", "Busca", "BuscaErro" }) k?.DeleteValue(n, false);
        }
        catch (Exception) { }
        return problem;
    }

    public static void Demo(string style)
    {
        if (!Available) return;
        Process.Start(new ProcessStartInfo(HelperPath, "--demo " + style) { UseShellExecute = false })?.Dispose();
    }

    static bool? Flag(string name)
    {
        using var k = Registry.CurrentUser.OpenSubKey(ConfigKey);
        return k?.GetValue(name) is int v ? v != 0 : null;
    }

    static bool HasRun(string name)
    {
        using var k = Registry.CurrentUser.OpenSubKey(RunKey);
        return k?.GetValue(name) is string;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern nint FindWindowW(string cls, string? name);
    [DllImport("user32.dll")] static extern int PostMessageW(nint h, uint m, nint w, nint l);
}

/// <summary>Alt+Tab da Aurora (parte do ajudante).</summary>
public static class AltTab
{
    public static readonly string[] Styles = ["Fileira", "Carrossel", "Pilha", "Grade", "Arco", "Roda", "Icones", "Destaque", "Circulo", "CirculoCentro"];
    public static readonly (string Key, string Nome)[] Fundos =
        [("Escuro", "Escuro"), ("Fosco", "Fosco"), ("Desfocado", "Desfocado"), ("Transparente", "Transparente"), ("Destaque", "Cor de destaque")];

    public static string Fundo
    {
        get => Ajudante.GetText("AltTabFundo") is { } v && Fundos.Any(f => f.Key == v) ? v : "Escuro";
        set => Ajudante.SetText("AltTabFundo", value); // o ajudante lê na próxima vez que o Alt+Tab abrir
    }

    public static bool Available => Ajudante.Available;
    public static bool Running => Ajudante.Running;
    public static bool Enabled => Ajudante.AltTabOn;

    public static string Style
    {
        get => Ajudante.GetText("AltTabEstilo") is { } v && Styles.Contains(v) ? v : "Fileira";
        set => Ajudante.SetText("AltTabEstilo", value); // o ajudante lê na próxima vez que o Alt+Tab abrir
    }

    public static void Enable()
    {
        if (Ajudante.Set(altTab: true) is { } p) throw new InvalidOperationException(p);
    }

    public static string? Disable() => Ajudante.Set(altTab: false);

    public static void Demo(string style) => Ajudante.Demo(style);
}

/// <summary>"Claro de dia, escuro de noite" (parte do ajudante, que confere o horário a cada minuto).</summary>
public static class TemaAuto
{
    public static bool Enabled => Ajudante.TemaOn;

    static string Hora(string nome, string padrao) =>
        Ajudante.GetText(nome) is { } v && TimeSpan.TryParse(v, out var t) && t >= TimeSpan.Zero && t < TimeSpan.FromDays(1)
            ? $"{t.Hours:00}:{t.Minutes:00}" : padrao;

    public static string ClaroAs
    {
        get => Hora("TemaClaroAs", "07:00");
        set { Ajudante.SetText("TemaClaroAs", value); Ajudante.Notify(); }
    }

    public static string EscuroAs
    {
        get => Hora("TemaEscuroAs", "18:30");
        set { Ajudante.SetText("TemaEscuroAs", value); Ajudante.Notify(); }
    }

    /// <summary>Imagem de fundo do dia e da noite ("" = não troca a imagem).</summary>
    public static string PapelDia
    {
        get => Ajudante.GetText("PapelDia") ?? "";
        set { Ajudante.SetText("PapelDia", value); Ajudante.Notify(); }
    }

    public static string PapelNoite
    {
        get => Ajudante.GetText("PapelNoite") ?? "";
        set { Ajudante.SetText("PapelNoite", value); Ajudante.Notify(); }
    }

    /// <summary>Pelos horários escolhidos, agora é dia? (o mesmo cálculo do ajudante)</summary>
    public static bool EhDiaAgora
    {
        get
        {
            var claro = TimeSpan.Parse(ClaroAs); var escuro = TimeSpan.Parse(EscuroAs);
            var t = DateTime.Now.TimeOfDay;
            return claro <= escuro ? t >= claro && t < escuro : t >= claro || t < escuro;
        }
    }

    public static string? Set(bool on) => Ajudante.Set(tema: on);
}

/// <summary>Busca rápida com Alt+Espaço (parte do ajudante).</summary>
public static class BuscaRapida
{
    public static bool Enabled => Ajudante.BuscaOn;
    public static string? Set(bool on) => Ajudante.Set(busca: on);

    /// <summary>Se o atalho não pôde ser usado (outro programa já tem Alt+Espaço), o ajudante avisa aqui.</summary>
    public static string? Erro => Ajudante.GetText("BuscaErro") is { Length: > 0 } e ? e : null;

    public static void Demo()
    {
        if (!Ajudante.Available) return;
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Ajudante.HelperPath, "--busca-demo \"\" 8")
            { UseShellExecute = false })?.Dispose();
    }
}
