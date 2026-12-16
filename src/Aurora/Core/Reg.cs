using Microsoft.Win32;

namespace Aurora.Core;

/// <summary>Leitura e escrita nas configurações do usuário atual (HKCU). Não precisa de administrador.</summary>
internal static class Reg
{
    public const string Personalize = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
    public const string Dwm = @"Software\Microsoft\Windows\DWM";
    public const string Accent = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Accent";
    public const string Desktop = @"Control Panel\Desktop";
    public const string Advanced = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced";
    public const string Search = @"Software\Microsoft\Windows\CurrentVersion\Search";
    public const string CursorsKey = @"Control Panel\Cursors";
    public const string VisualEffects =@"Software\Microsoft\Windows\CurrentVersion\Explorer\VisualEffects";

    public static object? Get(string path, string name)
    {
        using var k = Registry.CurrentUser.OpenSubKey(path);
        return k?.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
    }

    public static RegistryValueKind? Kind(string path, string name)
    {
        using var k = Registry.CurrentUser.OpenSubKey(path);
        if (k == null || !k.GetValueNames().Contains(name, StringComparer.OrdinalIgnoreCase)) return null;
        return k.GetValueKind(name);
    }

    public static uint? GetDword(string path, string name) => Get(path, name) is int i ? unchecked((uint)i) : null;

    public static void SetDword(string path, string name, uint value)
    {
        using var k = Registry.CurrentUser.CreateSubKey(path, true);
        k.SetValue(name, unchecked((int)value), RegistryValueKind.DWord);
    }

    public static void Set(string path, string name, object value, RegistryValueKind kind)
    {
        using var k = Registry.CurrentUser.CreateSubKey(path, true);
        k.SetValue(name, value, kind);
    }

    public static void Delete(string path, string name)
    {
        using var k = Registry.CurrentUser.OpenSubKey(path, true);
        k?.DeleteValue(name, false);
    }
}
