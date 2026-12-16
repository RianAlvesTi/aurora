using System.Runtime.InteropServices;
using System.Text;

namespace Aurora.Core;

/// <summary>Chamadas oficiais e documentadas do Windows (user32). Nada aqui entra em outros processos.</summary>
internal static class Native
{
    public const uint SPI_SETDESKWALLPAPER = 0x0014;
    public const uint SPI_GETDESKWALLPAPER = 0x0073;
    public const uint SPI_GETDROPSHADOW = 0x1024;
    public const uint SPI_SETDROPSHADOW = 0x1025;
    public const uint SPIF_UPDATEINIFILE = 0x01;
    public const uint SPIF_SENDCHANGE = 0x02;

    [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool SpiString(uint action, uint param, string value, uint flags);

    [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool SpiBuffer(uint action, uint param, StringBuilder value, uint flags);

    [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW", SetLastError = true)]
    private static extern bool SpiRefInt(uint action, uint param, ref int value, uint flags);

    [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW", SetLastError = true)]
    private static extern bool SpiPtr(uint action, uint param, IntPtr value, uint flags);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr SendMessageTimeout(IntPtr hWnd, uint msg, UIntPtr wParam, string lParam,
        uint flags, uint timeout, out UIntPtr result);

    [DllImport("user32.dll")]
    public static extern int GetSystemMetrics(int index);

    public static string GetWallpaper()
    {
        var sb = new StringBuilder(1024);
        return SpiBuffer(SPI_GETDESKWALLPAPER, (uint)sb.Capacity, sb, 0) ? sb.ToString() : "";
    }

    public static bool SetWallpaper(string path) =>
        SpiString(SPI_SETDESKWALLPAPER, 0, path, SPIF_UPDATEINIFILE | SPIF_SENDCHANGE);

    public static bool GetDropShadow()
    {
        int v = 0;
        SpiRefInt(SPI_GETDROPSHADOW, 0, ref v, 0);
        return v != 0;
    }

    public static bool SetDropShadow(bool on) =>
        SpiPtr(SPI_SETDROPSHADOW, 0, on ? 1 : 0, SPIF_UPDATEINIFILE | SPIF_SENDCHANGE);

    /// <summary>Faz o Windows reler os cursores do registro (o mesmo que o botão "Aplicar" das propriedades do mouse).</summary>
    public static void ReloadCursors()
    {
        const uint SPI_SETCURSORS = 0x0057;
        SpiPtr(SPI_SETCURSORS, 0, IntPtr.Zero, SPIF_UPDATEINIFILE | SPIF_SENDCHANGE);
    }

    /// <summary>
    /// Muda o tamanho do cursor (32 = normal). É o comando que a tela de Configurações usa; só gravar no
    /// registro não basta, porque o Windows regrava o tamanho antigo quando relê os cursores.
    /// </summary>
    public static bool SetCursorSize(int size)
    {
        const uint SPI_SETCURSORSIZE = 0x2029;
        return SpiPtr(SPI_SETCURSORSIZE, 0, Math.Clamp(size, 32, 256), SPIF_UPDATEINIFILE | SPIF_SENDCHANGE);
    }

    /// <summary>Avisa todas as janelas (inclusive a barra de tarefas) que uma configuração mudou.</summary>
    public static void Broadcast(string area)
    {
        const uint WM_SETTINGCHANGE = 0x001A, SMTO_ABORTIFHUNG = 0x0002;
        SendMessageTimeout(0xffff, WM_SETTINGCHANGE, UIntPtr.Zero, area, SMTO_ABORTIFHUNG, 1000, out _);
    }
}
