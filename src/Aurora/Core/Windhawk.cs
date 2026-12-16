using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using Microsoft.Win32;

namespace Aurora.Core;

/// <summary>
/// Ponte com o Windhawk (extensão "Windows 11 Taskbar Styler").
/// O Aurora não coloca código em nenhum processo: quem faz isso é o Windhawk.
/// O Aurora só escolhe qual visual a extensão usa. Essa configuração fica numa área
/// protegida do Windows, por isso o Windows pede permissão (tela do "Sim/Não") ao trocar.
/// </summary>
public static class Windhawk
{
    const string ModKey = @"SOFTWARE\Windhawk\Engine\Mods\windows-11-taskbar-styler";

    /// <summary>Visuais que o Aurora oferece. "" = barra normal do Windows.</summary>
    public static readonly string[] AllowedThemes = ["", "TranslucentTaskbar", "SimplyTransparent", "DockLike"];

    /// <summary>Só aceita nomes simples de visual (letras e números), nunca outro tipo de texto.</summary>
    public static bool IsValidName(string theme) =>
        theme.Length <= 40 && theme.All(char.IsAsciiLetterOrDigit);

    static string ExePath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Windhawk", "windhawk.exe");

    public static bool IsInstalled => File.Exists(ExePath);

    public static bool StylerInstalled
    {
        get { using var k = Registry.LocalMachine.OpenSubKey(ModKey); return k != null; }
    }

    public static bool StylerEnabled
    {
        get
        {
            using var k = Registry.LocalMachine.OpenSubKey(ModKey);
            return k != null && (k.GetValue("Disabled") is not int d || d == 0);
        }
    }

    public static string? CurrentTheme
    {
        get
        {
            using var k = Registry.LocalMachine.OpenSubKey(ModKey + @"\Settings");
            return k?.GetValue("theme") as string;
        }
    }

    /// <summary>Pede ao Windows permissão e troca o visual da barra. Devolve false se a pessoa disser "Não".</summary>
    public static bool RequestTheme(string theme)
    {
        if (!IsValidName(theme)) return false;
        var exe = Environment.ProcessPath!;
        try
        {
            using var p = Process.Start(new ProcessStartInfo(exe)
            {
                ArgumentList = { "--windhawk", theme == "" ? "normal" : theme },
                UseShellExecute = true,
                Verb = "runas",
            });
            p!.WaitForExit(30_000);
            return p.ExitCode == 0;
        }
        catch (Win32Exception) { return false; } // clicou em "Não" na tela de permissão
    }

    /// <summary>Roda só no modo com permissão de administrador. Só grava o nome de um visual, nada mais.</summary>
    public static int ApplyElevated(string arg)
    {
        var theme = arg == "normal" ? "" : arg;
        if (!IsValidName(theme)) return 2;
        try
        {
            using var mod = Registry.LocalMachine.OpenSubKey(ModKey, true);
            using var settings = Registry.LocalMachine.OpenSubKey(ModKey + @"\Settings", true);
            if (mod == null || settings == null) return 3;
            settings.SetValue("theme", theme, RegistryValueKind.String);
            // O Windhawk vê esse horário mudar e recarrega o visual na hora.
            mod.SetValue("SettingsChangeTime", (int)DateTimeOffset.UtcNow.ToUnixTimeSeconds(), RegistryValueKind.DWord);
            return 0;
        }
        catch (Exception) { return 1; }
    }
}
