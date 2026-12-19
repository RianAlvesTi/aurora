using System.Runtime.InteropServices;

namespace AuroraAjudante;

/// <summary>Funções do próprio Windows usadas pelo ajudante (janelas, teclado, miniaturas do DWM e desenho).</summary>
static unsafe class Win
{
    // Teclado
    public const int WH_KEYBOARD_LL = 13;
    public const int WM_KEYDOWN = 0x100, WM_KEYUP = 0x101, WM_SYSKEYDOWN = 0x104, WM_SYSKEYUP = 0x105;
    public const uint VK_TAB = 0x09, VK_RETURN = 0x0D, VK_SHIFT = 0x10, VK_CONTROL = 0x11, VK_MENU = 0x12,
        VK_ESCAPE = 0x1B, VK_LEFT = 0x25, VK_UP = 0x26, VK_RIGHT = 0x27, VK_DOWN = 0x28,
        VK_LMENU = 0xA4, VK_RMENU = 0xA5;
    public const uint LLKHF_INJECTED = 0x10, LLKHF_ALTDOWN = 0x20;

    // Mensagens de janela
    public const uint WM_DESTROY = 0x0002, WM_PAINT = 0x000F, WM_CLOSE = 0x0010, WM_ERASEBKGND = 0x0014,
        WM_TIMER = 0x0113, WM_LBUTTONDOWN = 0x0201, WM_GETICON = 0x007F, WM_MOUSEACTIVATE = 0x0021,
        WM_DISPLAYCHANGE = 0x007E, WM_APP = 0x8000;

    public const int GWL_STYLE = -16, GWL_EXSTYLE = -20, GCLP_HICON = -14, GCLP_HICONSM = -34;
    public const uint WS_POPUP = 0x80000000, WS_EX_TOPMOST = 0x8, WS_EX_TOOLWINDOW = 0x80, WS_EX_APPWINDOW = 0x40000,
        WS_EX_NOACTIVATE = 0x08000000, WS_EX_LAYERED = 0x80000;
    public const uint WS_CHILD = 0x40000000, WS_VISIBLE = 0x10000000, WS_CLIPSIBLINGS = 0x04000000;
    public const int SW_HIDE = 0, SW_SHOWNOACTIVATE = 4, SW_RESTORE = 9;
    public const uint SWP_NOACTIVATE = 0x10, SWP_SHOWWINDOW = 0x40;
    public const uint GW_OWNER = 4;
    public const int MA_NOACTIVATE = 3;

    [StructLayout(LayoutKind.Sequential)]
    public struct KBDLLHOOKSTRUCT { public uint vkCode, scanCode, flags, time; public nint dwExtraInfo; }

    [StructLayout(LayoutKind.Sequential)]
    public struct RECT
    {
        public int Left, Top, Right, Bottom;
        public RECT(int l, int t, int r, int b) { Left = l; Top = t; Right = r; Bottom = b; }
        public readonly int Width => Right - Left;
        public readonly int Height => Bottom - Top;
    }

    [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] public struct SIZE { public int cx, cy; }

    [StructLayout(LayoutKind.Sequential)]
    public struct MSG { public nint hwnd; public uint message; public nint wParam, lParam; public uint time; public POINT pt; public uint lPrivate; }

    [StructLayout(LayoutKind.Sequential)]
    public struct WNDCLASSEX
    {
        public uint cbSize, style; public nint lpfnWndProc; public int cbClsExtra, cbWndExtra;
        public nint hInstance, hIcon, hCursor, hbrBackground, lpszMenuName, lpszClassName, hIconSm;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct MONITORINFO { public uint cbSize; public RECT rcMonitor, rcWork; public uint dwFlags; }

    [StructLayout(LayoutKind.Sequential)]
    public struct WINDOWPLACEMENT { public uint length, flags, showCmd; public POINT min, max; public RECT normal; }

    public const uint DWM_TNP_RECTDESTINATION = 0x1, DWM_TNP_OPACITY = 0x4, DWM_TNP_VISIBLE = 0x8,
        DWM_TNP_SOURCECLIENTAREAONLY = 0x10;

    [StructLayout(LayoutKind.Sequential)]
    public struct DWM_THUMBNAIL_PROPERTIES
    {
        public uint dwFlags; public RECT rcDestination, rcSource; public byte opacity;
        public int fVisible, fSourceClientAreaOnly;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct BITMAPINFOHEADER
    {
        public uint biSize; public int biWidth, biHeight; public ushort biPlanes, biBitCount;
        public uint biCompression, biSizeImage; public int biXPelsPerMeter, biYPelsPerMeter; public uint biClrUsed, biClrImportant;
    }

    public delegate nint WndProc(nint hwnd, uint msg, nint wParam, nint lParam);
    public delegate nint HookProc(int code, nint wParam, nint lParam);
    public delegate int EnumProc(nint hwnd, nint lParam);

    const string U = "user32.dll", G = "gdi32.dll", D = "dwmapi.dll", K = "kernel32.dll";

    [DllImport(U)] public static extern ushort RegisterClassExW(ref WNDCLASSEX wc);
    [DllImport(U, CharSet = CharSet.Unicode, SetLastError = true)] public static extern nint CreateWindowExW(uint ex, string cls, string name, uint style,
        int x, int y, int w, int h, nint parent, nint menu, nint inst, nint param);
    [DllImport(U)] public static extern nint DefWindowProcW(nint h, uint m, nint w, nint l);
    [DllImport(U)] public static extern int GetMessageW(out MSG m, nint h, uint min, uint max);
    [DllImport(U)] public static extern int TranslateMessage(ref MSG m);
    [DllImport(U)] public static extern nint DispatchMessageW(ref MSG m);
    [DllImport(U)] public static extern int PostMessageW(nint h, uint m, nint w, nint l);
    [DllImport(U)] public static extern void PostQuitMessage(int code);
    [DllImport(U)] public static extern int DestroyWindow(nint h);
    [DllImport(U)] public static extern int ShowWindow(nint h, int cmd);
    [DllImport(U)] public static extern int SetWindowPos(nint h, nint after, int x, int y, int cx, int cy, uint flags);
    [DllImport(U)] public static extern int InvalidateRect(nint h, nint rect, int erase);
    [DllImport(U)] public static extern int ValidateRect(nint h, nint rect);
    [DllImport(U)] public static extern nint SetTimer(nint h, nint id, uint ms, nint proc);
    [DllImport(U, CharSet = CharSet.Unicode)] public static extern uint RegisterWindowMessageW(string name);
    [DllImport(U)] public static extern int KillTimer(nint h, nint id);
    [DllImport(U)] public static extern nint SetWindowsHookExW(int id, HookProc proc, nint mod, uint thread);
    [DllImport(U)] public static extern nint CallNextHookEx(nint hook, int code, nint w, nint l);
    [DllImport(U)] public static extern int UnhookWindowsHookEx(nint hook);
    [DllImport(U)] public static extern short GetAsyncKeyState(int vk);
    [DllImport(U)] public static extern void keybd_event(byte vk, byte scan, uint flags, nint extra);
    [DllImport(U)] public static extern int EnumWindows(EnumProc proc, nint l);
    [DllImport(U)] public static extern int IsWindowVisible(nint h);
    [DllImport(U)] public static extern int IsWindow(nint h);
    [DllImport(U)] public static extern int IsIconic(nint h);
    [DllImport(U)] public static extern nint GetWindow(nint h, uint cmd);
    [DllImport(U)] public static extern nint GetWindowLongPtrW(nint h, int idx);
    [DllImport(U)] public static extern nint GetClassLongPtrW(nint h, int idx);
    [DllImport(U)] public static extern int GetWindowTextLengthW(nint h);
    [DllImport(U, CharSet = CharSet.Unicode)] public static extern int GetWindowTextW(nint h, char* buf, int max);
    [DllImport(U, CharSet = CharSet.Unicode)] public static extern int GetClassNameW(nint h, char* buf, int max);
    [DllImport(U)] public static extern int GetWindowPlacement(nint h, ref WINDOWPLACEMENT wp);
    [DllImport(U)] public static extern int SetForegroundWindow(nint h);
    [DllImport(U)] public static extern void SwitchToThisWindow(nint h, int altTab);
    [DllImport(U)] public static extern nint GetForegroundWindow();
    [DllImport(U)] public static extern int GetCursorPos(out POINT p);
    [DllImport(U)] public static extern int SetCursorPos(int x, int y);
    [DllImport(G)] public static extern int Polygon(nint dc, POINT* pts, int n);
    [DllImport(G)] public static extern int Ellipse(nint dc, int l, int t, int r, int b);
    [StructLayout(LayoutKind.Sequential)] public struct ACCENT_POLICY { public int AccentState, AccentFlags; public uint GradientColor; public int AnimationId; }
    [StructLayout(LayoutKind.Sequential)] public struct WINCOMPATTRDATA { public int Attrib; public void* Data; public int Size; }
    /// <summary>Fundo fosco/desfocado/transparente atrás da janela (o mesmo que a barra e o Iniciar usam).</summary>
    [DllImport(U)] public static extern int SetWindowCompositionAttribute(nint h, ref WINCOMPATTRDATA d);
    [DllImport(U)] public static extern nint MonitorFromPoint(POINT p, uint flags);
    [DllImport(U)] public static extern nint MonitorFromWindow(nint h, uint flags);
    [DllImport(U)] public static extern int GetMonitorInfoW(nint mon, ref MONITORINFO mi);
    [DllImport(U)] public static extern nint SendMessageTimeoutW(nint h, uint m, nint w, nint l, uint flags, uint ms, out nint result);
    [DllImport(U)] public static extern nint LoadIconW(nint inst, nint name);
    [DllImport(U)] public static extern nint LoadCursorW(nint inst, nint name);
    [DllImport(U)] public static extern int DrawIconEx(nint dc, int x, int y, nint icon, int w, int h, uint step, nint brush, uint flags);
    [DllImport(U)] public static extern nint GetDC(nint h);
    [DllImport(U)] public static extern int ReleaseDC(nint h, nint dc);
    [DllImport(U)] public static extern int FillRect(nint dc, ref RECT r, nint brush);
    [DllImport(U, CharSet = CharSet.Unicode)] public static extern int DrawTextW(nint dc, string text, int len, ref RECT r, uint fmt);
    [DllImport(U, SetLastError = true)] public static extern int SetLayeredWindowAttributes(nint h, uint key, byte alpha, uint flags);
    [DllImport(U)] public static extern nint SetProcessDpiAwarenessContext(nint ctx);
    [DllImport(U, CharSet = CharSet.Unicode)] public static extern nint FindWindowW(string cls, string? name);
    [DllImport(U)] public static extern uint GetWindowThreadProcessId(nint h, out uint pid);

    [DllImport(G)] public static extern nint CreateSolidBrush(uint color);
    [DllImport(G)] public static extern nint CreatePen(int style, int width, uint color);
    [DllImport(G)] public static extern nint GetStockObject(int obj);
    [DllImport(G)] public static extern nint SelectObject(nint dc, nint obj);
    [DllImport(G)] public static extern int DeleteObject(nint obj);
    [DllImport(G)] public static extern int RoundRect(nint dc, int l, int t, int r, int b, int w, int h);
    [DllImport(G)] public static extern int SetBkMode(nint dc, int mode);
    [DllImport(G)] public static extern uint SetTextColor(nint dc, uint color);
    [DllImport(G, CharSet = CharSet.Unicode)] public static extern nint CreateFontW(int h, int w, int esc, int orient, int weight,
        uint italic, uint underline, uint strike, uint charset, uint outPrec, uint clipPrec, uint quality, uint pitch, string face);
    [DllImport(G)] public static extern nint CreateCompatibleDC(nint dc);
    [DllImport(G)] public static extern nint CreateCompatibleBitmap(nint dc, int w, int h);
    [DllImport(G)] public static extern int DeleteDC(nint dc);
    [DllImport(G)] public static extern nint CreateDIBSection(nint dc, ref BITMAPINFOHEADER bmi, uint usage, out nint bits, nint section, uint offset);
    [StructLayout(LayoutKind.Sequential)] public struct BLENDFUNCTION { public byte BlendOp, BlendFlags, SourceConstantAlpha, AlphaFormat; }
    [DllImport(U, SetLastError = true)] public static extern int UpdateLayeredWindow(nint h, nint dcDst, POINT* ptDst, SIZE* size, nint dcSrc, POINT* ptSrc, uint key, BLENDFUNCTION* blend, uint flags);
    [DllImport(G)] public static extern int BitBlt(nint dst, int x, int y, int w, int h, nint src, int sx, int sy, uint rop);

    [DllImport(D)] public static extern int DwmRegisterThumbnail(nint dest, nint src, out nint thumb);
    [DllImport(D)] public static extern int DwmUnregisterThumbnail(nint thumb);
    [DllImport(D)] public static extern int DwmUpdateThumbnailProperties(nint thumb, ref DWM_THUMBNAIL_PROPERTIES p);
    [DllImport(D)] public static extern int DwmQueryThumbnailSourceSize(nint thumb, out SIZE size);
    [DllImport(D)] public static extern int DwmGetWindowAttribute(nint h, int attr, out int value, int size);
    [DllImport(D)] public static extern int DwmSetWindowAttribute(nint h, int attr, ref int value, int size);

    [DllImport(U)] public static extern int DestroyIcon(nint icon);
    [DllImport(U, SetLastError = true)] public static extern nint SetParent(nint child, nint parent);
    [DllImport(U)] public static extern nint SetWindowLongPtrW(nint h, int idx, nint value);
    [DllImport(U)] public static extern int EnumChildWindows(nint parent, EnumProc proc, nint l);
    [DllImport(U)] public static extern nint GetParent(nint h);
    [DllImport(U)] public static extern int GetSystemMetrics(int idx);
    [DllImport(U)] public static extern int IsZoomed(nint h);
    [DllImport(U)] public static extern int GetWindowRect(nint h, out RECT r);
    [DllImport(U, CharSet = CharSet.Unicode)] public static extern int SystemParametersInfoW(uint action, uint param, char* pv, uint flags);
    [DllImport("shell32.dll")] public static extern int SHQueryUserNotificationState(out int state);
    [DllImport(G)] public static extern int SetStretchBltMode(nint dc, int mode);
    [DllImport(G)] public static extern int SetBrushOrgEx(nint dc, int x, int y, nint old);
    [DllImport(G)] public static extern int StretchDIBits(nint dc, int xd, int yd, int wd, int hd, int xs, int ys, int ws, int hs,
        void* bits, ref BITMAPINFOHEADER bmi, uint usage, uint rop);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] public static extern int SHDefExtractIconW(string file, int index, uint flags,
        out nint large, out nint small, uint sizes);
    [DllImport(K)] public static extern nint OpenProcess(uint access, int inherit, uint pid);
    [DllImport(K)] public static extern int CloseHandle(nint h);
    [DllImport(K, CharSet = CharSet.Unicode)] public static extern int QueryFullProcessImageNameW(nint proc, uint flags, char* buf, ref int size);
    [DllImport(K)] public static extern nint GetModuleHandleW(nint name);
    [DllImport(K)] public static extern nint GetCurrentProcess();
    [DllImport(K)] public static extern int SetProcessWorkingSetSize(nint proc, nint min, nint max);

    public static uint Rgb(int r, int g, int b) => (uint)(r | (g << 8) | (b << 16));

    public static string WindowText(nint h)
    {
        int n = GetWindowTextLengthW(h);
        if (n <= 0) return "";
        var buf = stackalloc char[Math.Min(n + 1, 512)];
        int got = GetWindowTextW(h, buf, Math.Min(n + 1, 512));
        return new string(buf, 0, got);
    }

    public static string ClassName(nint h)
    {
        var buf = stackalloc char[256];
        int got = GetClassNameW(h, buf, 256);
        return new string(buf, 0, got);
    }

    /// <summary>Caminho do programa dono da janela (ex.: C:\...\notepad.exe), ou "" se não der para saber.</summary>
    public static string ExePath(nint h)
    {
        GetWindowThreadProcessId(h, out uint pid);
        var proc = OpenProcess(0x1000 /*QUERY_LIMITED_INFORMATION*/, 0, pid);
        if (proc == 0) return "";
        try
        {
            var buf = stackalloc char[1024];
            int size = 1024;
            return QueryFullProcessImageNameW(proc, 0, buf, ref size) != 0 ? new string(buf, 0, size) : "";
        }
        finally { CloseHandle(proc); }
    }

    /// <summary>Devolve ao Windows a memória que o ajudante não está usando agora.</summary>
    public static void TrimMemory()
    {
        GC.Collect(2, GCCollectionMode.Forced, true, true);
        SetProcessWorkingSetSize(GetCurrentProcess(), -1, -1);
    }
}
