using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace Aurora.Core;

/// <summary>
/// Liga, desliga e configura o Alt+Tab do Aurora (o programa AuroraAjudante.exe, na mesma pasta).
/// Ligado = o ajudante abre junto com o Windows (entrada "Aurora" em Inicializar do usuário).
/// </summary>
public static class AltTab
{
    public static readonly string[] Styles = ["Fileira", "Carrossel", "Pilha", "Grade", "Arco", "Roda", "Icones", "Destaque"];

    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string RunName = "Aurora Alt+Tab";
    const string ConfigKey = @"Software\Aurora";
    const string StyleName = "AltTabEstilo";

    public static string HelperPath => Path.Combine(AppContext.BaseDirectory, "AuroraAjudante.exe");
    public static bool Available => File.Exists(HelperPath);
    public static bool Running => FindWindowW("AuroraAjudante", null) != 0;

    public static bool Enabled
    {
        get
        {
            using var k = Registry.CurrentUser.OpenSubKey(RunKey);
            return k?.GetValue(RunName) is string;
        }
    }

    public static string Style
    {
        get
        {
            using var k = Registry.CurrentUser.OpenSubKey(ConfigKey);
            var v = k?.GetValue(StyleName) as string;
            return Styles.Contains(v) ? v! : "Fileira";
        }
        set
        {
            using var k = Registry.CurrentUser.CreateSubKey(ConfigKey);
            k.SetValue(StyleName, value); // o ajudante lê na próxima vez que o Alt+Tab abrir
        }
    }

    public static void Enable()
    {
        using (var k = Registry.CurrentUser.CreateSubKey(RunKey))
            k.SetValue(RunName, $"\"{HelperPath}\"");
        if (!Running) Process.Start(new ProcessStartInfo(HelperPath) { UseShellExecute = false })?.Dispose();
    }

    /// <summary>Desliga e tira do Inicializar. Devolve um texto se algo não deu certo.</summary>
    public static string? Disable()
    {
        try
        {
            using (var k = Registry.CurrentUser.OpenSubKey(RunKey, true))
                k?.DeleteValue(RunName, false);
            Stop();
            return null;
        }
        catch (Exception ex) { return "Alt+Tab do Aurora (" + ex.Message + ")"; }
    }

    static void Stop()
    {
        for (int i = 0; i < 20; i++)
        {
            var h = FindWindowW("AuroraAjudante", null);
            if (h == 0) return;
            PostMessageW(h, 0x0010 /*WM_CLOSE*/, 0, 0);
            Thread.Sleep(50);
        }
    }

    /// <summary>Mostra o estilo por alguns segundos, sem trocar de janela.</summary>
    public static void Demo(string style)
    {
        if (!Available || !Styles.Contains(style)) return;
        Process.Start(new ProcessStartInfo(HelperPath, "--demo " + style) { UseShellExecute = false })?.Dispose();
    }

    /// <summary>Usado pelo "Desfazer tudo": desliga e apaga a preferência de estilo.</summary>
    public static string? RestoreOriginal()
    {
        var problem = Disable();
        try
        {
            using var k = Registry.CurrentUser.OpenSubKey(ConfigKey, true);
            k?.DeleteValue(StyleName, false);
        }
        catch (Exception) { }
        return problem;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern nint FindWindowW(string cls, string? name);
    [DllImport("user32.dll")] static extern int PostMessageW(nint h, uint m, nint w, nint l);
}
