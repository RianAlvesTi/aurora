using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace Aurora.Core;

/// <summary>
/// O ajudante do Aurora (AuroraAjudante.exe, na mesma pasta): um programa pequeno que fica ligado só
/// quando alguma parte dele está em uso, o Alt+Tab e/ou o papel de parede animado.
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
    public static bool PapelOn => Flag("PapelAnimado") ?? false;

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
    public static string? Set(bool? altTab = null, bool? papel = null)
    {
        try
        {
            bool a = altTab ?? AltTabOn, p = papel ?? PapelOn;
            using (var k = Registry.CurrentUser.CreateSubKey(ConfigKey))
            {
                k.SetValue("AltTab", a ? 1 : 0, RegistryValueKind.DWord);
                k.SetValue("PapelAnimado", p ? 1 : 0, RegistryValueKind.DWord);
            }
            using (var run = Registry.CurrentUser.CreateSubKey(RunKey))
            {
                run.DeleteValue(OldRunName, false);
                if (a || p) run.SetValue(RunName, $"\"{HelperPath}\"");
                else run.DeleteValue(RunName, false);
            }
            Notify();
            return null;
        }
        catch (Exception ex) { return "ajudante do Aurora (" + ex.Message + ")"; }
    }

    /// <summary>Avisa o ajudante que algo mudou (ou abre ele, se precisar e não estiver aberto).</summary>
    public static void Notify()
    {
        var h = FindWindowW("AuroraAjudante", null);
        if (h != 0) PostMessageW(h, MsgReload, 0, 0);
        else if ((AltTabOn || PapelOn) && Available)
            Process.Start(new ProcessStartInfo(HelperPath) { UseShellExecute = false })?.Dispose();
    }

    /// <summary>Usado pelo "Desfazer tudo": desliga tudo e apaga as preferências do ajudante.</summary>
    public static string? RestoreOriginal()
    {
        var problem = Set(false, false);
        try
        {
            using var k = Registry.CurrentUser.OpenSubKey(ConfigKey, true);
            foreach (var n in new[] { "AltTab", "PapelAnimado", "AltTabEstilo", "AltTabFundo", "PapelVelocidade" }) k?.DeleteValue(n, false);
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

/// <summary>Alt+Tab do Aurora (parte do ajudante).</summary>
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

/// <summary>Papel de parede animado "Aurora" (parte do ajudante).</summary>
public static class PapelAnimado
{
    public static readonly string[] Speeds = ["Calma", "Normal", "Viva"];

    public static bool Enabled => Ajudante.PapelOn;

    public static string Speed
    {
        get => Ajudante.GetText("PapelVelocidade") is { } v && Speeds.Contains(v) ? v : "Normal";
        set { Ajudante.SetText("PapelVelocidade", value); Ajudante.Notify(); }
    }

    public static string? Set(bool on) => Ajudante.Set(papel: on);

    /// <summary>Quando a cor de destaque muda, o papel animado troca de cor junto.</summary>
    public static void Refresh() { if (Enabled) Ajudante.Notify(); }
}
