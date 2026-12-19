using System.Runtime.InteropServices;
using Microsoft.Win32;
using static AuroraAjudante.Win;

namespace AuroraAjudante;

/// <summary>
/// Papel de parede animado "Aurora": faixas de luz suaves que se mexem devagar, nas cores do destaque.
/// Fica atrás dos ícones da Área de Trabalho (a camada de fundo que o próprio Windows oferece com o
/// pedido 0x052C, o mesmo caminho dos programas de papel de parede animado; nada é injetado).
/// Leve: desenha numa imagem pequena e o Windows estica para a tela. Pausa sozinho quando a Área de
/// Trabalho não aparece (jogo, tela cheia, janela maximizada, apresentação).
/// </summary>
sealed unsafe class Papel
{
    const string ClassName = "AuroraPapel";
    const nint TimerFrame = 1;

    readonly WndProc _proc;
    nint _hwnd, _progman;
    int _x, _y, _w, _h;     // área de todas as telas, em pixels
    int _lw, _lh;           // tamanho da imagem pequena
    uint[] _px = [];
    uint[] _mid = [];       // imagem média (metade da tela), suavizada por nós
    uint[] _row = [];
    int _mw, _mh;
    int[] _x0 = [], _fx = [];
    double _t;              // tempo da animação (segundos)
    long _last;
    bool _paused, _comWorkerW;
    double _speed = 1;
    (double r, double g, double b)[] _cores = new (double, double, double)[3];
    (double r, double g, double b) _ceuTopo = (6, 8, 18), _ceuBase = (12, 16, 32);
    static bool _registered;
    // Tabela pronta de e^(-d²) para d² de 0 a 10,24 (a conta exata é cara e não muda nada na tela).
    static readonly float[] Brilho = Enumerable.Range(0, 1025).Select(i => (float)Math.Exp(-i / 100.0)).ToArray();

    public bool Running => _hwnd != 0;
    /// <summary>Nos testes: não pausa e informa onde salvar uma foto do desenho.</summary>
    public string? TestPhoto { get; set; }

    public Papel() => _proc = WndProcImpl;

    public void Start()
    {
        if (_hwnd != 0) return;
        _progman = FindProgman();
        Log($"progman={_progman}");
        if (_progman == 0) return;

        // Pede ao Windows a camada de fundo (atrás dos ícones).
        SendMessageTimeoutW(_progman, 0x052C, 0xD, 1, 0, 1000, out _);
        _comWorkerW = FindWorkerW(_progman) != 0; // Windows 11 24H2+: a camada de fundo fica dentro do Progman

        var inst = GetModuleHandleW(0);
        if (!_registered)
        {
            fixed (char* cls = ClassName)
            {
                var wc = new WNDCLASSEX
                {
                    cbSize = (uint)sizeof(WNDCLASSEX),
                    lpfnWndProc = Marshal.GetFunctionPointerForDelegate(_proc),
                    hInstance = inst,
                    lpszClassName = (nint)cls,
                };
                RegisterClassExW(ref wc);
            }
            _registered = true;
        }

        _x = GetSystemMetrics(76); _y = GetSystemMetrics(77);   // SM_XVIRTUALSCREEN / SM_YVIRTUALSCREEN
        _w = GetSystemMetrics(78); _h = GetSystemMetrics(79);   // SM_CXVIRTUALSCREEN / SM_CYVIRTUALSCREEN
        _lw = Math.Max(64, _w / 6); _lh = Math.Max(36, _h / 6);
        _px = new uint[_lw * _lh];
        _mw = Math.Max(2, _w / 2); _mh = Math.Max(2, _h / 2);
        _mid = new uint[_mw * _mh];
        _row = new uint[_lw];
        _x0 = new int[_mw]; _fx = new int[_mw];
        for (int x = 0; x < _mw; x++)
        {
            double sx = x * (_lw - 1) / (double)(_mw - 1);
            _x0[x] = Math.Min(_lw - 2, (int)sx);
            _fx[x] = (int)((sx - _x0[x]) * 256);
        }
        LerPreferencias();

        // Filha da Área de Trabalho, logo abaixo da camada dos ícones (Windows 11 24H2+).
        // Ordem que funciona: nasce solta e já "transparente por camadas" com opacidade total,
        // vira filha (sem aparecer ainda) e só então entra na Área de Trabalho.
        // Testado na tela real (Windows 11 26300): só aparece com a imagem entregue pela placa de vídeo E com a
        // transparência ligada DEPOIS de a janela entrar na Área de Trabalho. As outras ordens ficam invisíveis.
        var variante = TestPhoto != null ? Environment.GetEnvironmentVariable("AURORA_PAPEL_SLWA") ?? "depois" : "depois";
        _hwnd = CreateWindowExW(WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE | (variante == "nenhum" ? 0 : WS_EX_LAYERED), ClassName, "Aurora papel animado", WS_POPUP,
            0, 0, _w, _h, 0, 0, inst, 0);
        Log($"criada={_hwnd} erro={Marshal.GetLastWin32Error()} variante={variante}");
        if (_hwnd == 0) return;
        var camadasOk = variante == "antes" ? SetLayeredWindowAttributes(_hwnd, 0, 255, 2 /*LWA_ALPHA*/) : -1;
        SetWindowLongPtrW(_hwnd, GWL_STYLE, unchecked((nint)(WS_CHILD | WS_CLIPSIBLINGS)));
        var pai = SetParent(_hwnd, _progman);
        Log($"camadas={camadasOk} SetParent={pai} erro={Marshal.GetLastWin32Error()} paiAgora={GetParent(_hwnd)} " +
            $"estiloEx={GetWindowLongPtrW(_hwnd, GWL_EXSTYLE):X} estilo={GetWindowLongPtrW(_hwnd, GWL_STYLE):X} tela={_w}x{_h}");
        var icones = FindChild(_progman, "SHELLDLL_DefView");
        // Mudar o estilo não basta para a janela aparecer: precisa avisar o Windows (FRAMECHANGED) e mostrar.
        nint depois = icones != 0 ? icones : 1 /*HWND_BOTTOM*/;
        if (TestPhoto != null && Environment.GetEnvironmentVariable("AURORA_PAPEL_TOPO") == "1") depois = 0; // só em teste: por cima de tudo
        SetWindowPos(_hwnd, depois, 0, 0, _w, _h, SWP_NOACTIVATE | SWP_SHOWWINDOW | 0x20 /*SWP_FRAMECHANGED*/);
        ShowWindow(_hwnd, 8 /*SW_SHOWNA*/);
        if (variante == "depois") Log($"SLWA depois={SetLayeredWindowAttributes(_hwnd, 0, 255, 2)}");
        GetWindowRect(_hwnd, out var rr);
        Log($"retangulo={rr.Left},{rr.Top},{rr.Right},{rr.Bottom} visivel={IsWindowVisible(_hwnd)}");
        _dx = Dx.Create(_hwnd, _mw, _mh);
        Log($"placa de vídeo={(_dx != null ? "ok" : "não deu " + Dx.LastError.ToString("X"))}");

        _last = Environment.TickCount64;
        _t = (DateTime.Now.TimeOfDay.TotalSeconds) % 3600; // começa num ponto diferente a cada vez
        Render();
        InvalidateRect(_hwnd, 0, 0);
        _paused = false;
        SetTimer(_hwnd, TimerFrame, 66, 0);   // ~15 quadros por segundo: o movimento é lento
    }

    public void Stop()
    {
        if (_hwnd == 0) return;
        if (TestPhoto != null)
        {
            SaveFrame(TestPhoto);
            double f = System.Diagnostics.Stopwatch.Frequency / 1000.0;
            Log($"quadros={_frames} desenho={_tRender / f / Math.Max(1, _frames):N2}ms esticar={_tBlit / f / Math.Max(1, _frames):N2}ms por quadro");
        }
        var h = _hwnd;
        _hwnd = 0;
        FreeDib(); // solta a placa de vídeo antes de fechar a janela
        if (IsWindow(h) != 0) DestroyWindow(h);
        _px = []; _mid = [];
        FreeDib();
        // Redesenha o papel de parede normal no lugar.
        var buf = stackalloc char[520];
        if (SystemParametersInfoW(0x0073 /*SPI_GETDESKWALLPAPER*/, 520, buf, 0) != 0)
            SystemParametersInfoW(0x0014 /*SPI_SETDESKWALLPAPER*/, 0, buf, 0);
    }

    /// <summary>O painel mudou alguma coisa (velocidade, cor): relê sem reiniciar.</summary>
    public void Reload()
    {
        if (_hwnd == 0) return;
        LerPreferencias();
        Render();
        InvalidateRect(_hwnd, 0, 0);
    }

    nint WndProcImpl(nint h, uint m, nint w, nint l)
    {
        switch (m)
        {
            case WM_TIMER:
                if (w == TimerFrame) Frame();
                return 0;
            case WM_ERASEBKGND: return 1;
            case WM_PAINT: Blit(); ValidateRect(h, 0); return 0;
        }
        return DefWindowProcW(h, m, w, l);
    }

    void Frame()
    {
        long now = Environment.TickCount64;
        double dt = Math.Min(0.25, (now - _last) / 1000.0);
        _last = now;
        if (_paused) return;
        _t += dt * _speed;
        long a = System.Diagnostics.Stopwatch.GetTimestamp();
        Render();
        long b = System.Diagnostics.Stopwatch.GetTimestamp();
        Blit();
        long c = System.Diagnostics.Stopwatch.GetTimestamp();
        _tRender += b - a; _tBlit += c - b; _frames++;
    }

    /// <summary>A cada 2 segundos: a Área de Trabalho está aparecendo? Se não, pausa (0% de processador).</summary>
    /// <summary>
    /// Chamado a cada 2 segundos pelo ajudante (não pela janela do papel: se o Explorador reinicia,
    /// ela some junto). Monta de novo se precisar e pausa quando a Área de Trabalho não aparece.
    /// </summary>
    public void Check()
    {
        if (_hwnd == 0 || IsWindow(_progman) == 0 || IsWindow(_hwnd) == 0
            || GetParent(_hwnd) != _progman || (_comWorkerW && FindWorkerW(_progman) == 0))
        {
            // O Explorador reiniciou (ou ainda não estava pronto): monta de novo.
            FreeDib();
            if (_hwnd != 0 && IsWindow(_hwnd) != 0) DestroyWindow(_hwnd);
            _hwnd = 0;
            Start();
            return;
        }
        bool pausar = false;
        if (TestPhoto != null) return;
        if (SHQueryUserNotificationState(out int state) == 0 && state is 2 or 3 or 4) pausar = true; // ocupado, jogo, apresentação
        var fg = GetForegroundWindow();
        if (!pausar && fg != 0 && fg != _progman && IsZoomed(fg) != 0) pausar = true;
        if (!pausar && fg != 0 && CobreAMonitor(fg)) pausar = true;
        if (pausar == _paused) return;
        _paused = pausar;
        if (_paused)
        {
            // Escondido: solta a placa de vídeo (é o que mais ocupa memória) e fica parado.
            KillTimer(_hwnd, TimerFrame);
            FreeDib();
            TrimMemory();
        }
        else
        {
            _dx ??= Dx.Create(_hwnd, _mw, _mh);
            _last = Environment.TickCount64;
            Frame();
            SetTimer(_hwnd, TimerFrame, 66, 0);
        }
    }

    static bool CobreAMonitor(nint fg)
    {
        var cls = Win.ClassName(fg);
        if (cls is "Progman" or "WorkerW" or "Shell_TrayWnd") return false;
        if (GetWindowRect(fg, out var r) == 0) return false;
        var mi = new MONITORINFO { cbSize = (uint)sizeof(MONITORINFO) };
        if (GetMonitorInfoW(MonitorFromWindow(fg, 2), ref mi) == 0) return false;
        var m = mi.rcMonitor;
        return r.Left <= m.Left && r.Top <= m.Top && r.Right >= m.Right && r.Bottom >= m.Bottom;
    }

    // ------------------------------------------------------------------ desenho

    void Render()
    {
        int lw = _lw, lh = _lh;
        double t = _t;
        var (c0, c1, c2) = (_cores[0], _cores[1], _cores[2]);
        var (st, sb) = (_ceuTopo, _ceuBase);
        Span<double> cen = stackalloc double[3], wid = stackalloc double[3], bri = stackalloc double[3];
        fixed (uint* px = _px)
        {
            for (int x = 0; x < lw; x++)
            {
                double u = x / (double)lw;
                for (int k = 0; k < 3; k++)
                {
                    cen[k] = 0.30 + 0.11 * k + 0.07 * Math.Sin(u * 3.1 + t * 0.11 * (k + 1) + k)
                             + 0.04 * Math.Sin(u * 7.3 - t * 0.17 + 2 * k);
                    wid[k] = 0.09 + 0.03 * Math.Sin(u * 2.0 + t * 0.07 + k);
                    bri[k] = (0.55 + 0.45 * Math.Sin(u * 5.0 + t * 0.20 + k * 1.7))
                             * (0.85 + 0.15 * Math.Sin(u * 41.0 + t * 0.6 + k)); // raios finos
                }
                for (int y = 0; y < lh; y++)
                {
                    double v = y / (double)lh;
                    // Céu: bem escuro no tom do destaque, um pouco mais claro embaixo.
                    double r = st.r + (sb.r - st.r) * v, g = st.g + (sb.g - st.g) * v, b = st.b + (sb.b - st.b) * v;
                    for (int k = 0; k < 3; k++)
                    {
                        double d = (v - cen[k]) / wid[k];
                        if (d > 0) d *= 0.55;          // a cortina cai mais devagar para baixo
                        double d2 = d * d;
                        if (d2 >= 10.24) continue;
                        double a = Brilho[(int)(d2 * 100)] * bri[k] * 0.9;
                        var c = k == 0 ? c0 : k == 1 ? c1 : c2;
                        r += c.r * a; g += c.g * a; b += c.b * a;
                    }
                    px[y * lw + x] = (uint)(Math.Min(255, (int)b) | (Math.Min(255, (int)g) << 8) | (Math.Min(255, (int)r) << 16));
                }
            }
        }
    }

    Dx? _dx;

    void Blit()
    {
        if (_hwnd == 0 || _px.Length == 0) return;
        Upscale();
        if (_dx != null)
        {
            // Caminho principal: a placa de vídeo recebe meia tela e estica (é o único que a Área de Trabalho mostra no 24H2+).
            fixed (uint* mid = _mid)
                if (!_dx.Present(mid) && _frames < 3) Log($"Present falhou {Dx.LastError:X}");
            return;
        }
        var dc = GetDC(_hwnd);
        SetStretchBltMode(dc, 3 /*COLORONCOLOR: só dobra, rápido*/);
        var bmi = new BITMAPINFOHEADER
        {
            biSize = (uint)sizeof(BITMAPINFOHEADER), biWidth = _mw, biHeight = -_mh, biPlanes = 1, biBitCount = 32,
        };
        fixed (uint* mid = _mid)
            StretchDIBits(dc, 0, 0, _w, _h, 0, 0, _mw, _mh, mid, ref bmi, 0, 0x00CC0020);
        ReleaseDC(_hwnd, dc);
    }

    void FreeDib()
    {
        _dx?.Dispose();
        _dx = null;
    }

    /// <summary>Aumenta a imagem pequena até a metade da tela misturando as cores vizinhas (sem degraus).</summary>
    void Upscale()
    {
        int lw = _lw, lh = _lh, mw = _mw, mh = _mh;
        fixed (uint* src = _px, dst = _mid, row = _row)
        fixed (int* x0 = _x0, fx = _fx)
        {
            for (int y = 0; y < mh; y++)
            {
                double sy = y * (lh - 1) / (double)(mh - 1);
                int y0 = Math.Min(lh - 2, (int)sy);
                uint fy = (uint)((sy - y0) * 256), iy = 256 - fy;
                uint* a = src + y0 * lw, b = a + lw;
                for (int x = 0; x < lw; x++)
                {
                    uint p = a[x], q = b[x];
                    uint rb = ((p & 0xFF00FF) * iy + (q & 0xFF00FF) * fy) >> 8 & 0xFF00FF;
                    uint g = ((p & 0x00FF00) * iy + (q & 0x00FF00) * fy) >> 8 & 0x00FF00;
                    row[x] = rb | g;
                }
                uint* o = dst + y * mw;
                for (int x = 0; x < mw; x++)
                {
                    uint p = row[x0[x]], q = row[x0[x] + 1], f = (uint)fx[x], i = 256 - f;
                    uint rb = ((p & 0xFF00FF) * i + (q & 0xFF00FF) * f) >> 8 & 0xFF00FF;
                    uint g = ((p & 0x00FF00) * i + (q & 0x00FF00) * f) >> 8 & 0x00FF00;
                    o[x] = rb | g | 0xFF000000; // opaco: a camada nova da Área de Trabalho respeita a transparência de cada ponto
                }
            }
        }
    }

    long _tRender, _tBlit, _frames;

    void Log(string s)
    {
        if (TestPhoto != null) File.AppendAllText(TestPhoto + ".log", DateTime.Now.ToString("HH:mm:ss.fff ") + s + Environment.NewLine);
    }

    void SaveFrame(string path)
    {
        using var fs = File.Create(path);
        using var w = new BinaryWriter(fs);
        int size = _lw * _lh * 4;
        w.Write((ushort)0x4D42); w.Write(54 + size); w.Write(0); w.Write(54);
        w.Write(40); w.Write(_lw); w.Write(-_lh); w.Write((ushort)1); w.Write((ushort)32); w.Write(0); w.Write(size);
        w.Write(0); w.Write(0); w.Write(0); w.Write(0);
        foreach (var p in _px) w.Write(p);
    }

    // ------------------------------------------------------------------ preferências

    void LerPreferencias()
    {
        var vel = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Aurora", "PapelVelocidade", null) as string;
        _speed = vel switch { "Calma" => 0.5, "Viva" => 2.0, _ => 1.0 };

        // Cores: tudo no tom da cor de destaque do Windows (as faixas variam só um pouquinho em volta dela).
        double hue = 160, sat = 0.75;
        if (Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\DWM", "AccentColor", null) is int abgr)
        {
            int r = abgr & 0xFF, g = (abgr >> 8) & 0xFF, b = (abgr >> 16) & 0xFF;
            hue = HueOf(r, g, b);
            sat = SatOf(r, g, b) < 0.12 ? 0.08 : 0.75;   // destaque cinza: aurora prateada
        }
        _cores[0] = Hsl(hue - 22, sat, 0.50);
        _cores[1] = Hsl(hue, sat, 0.60);
        _cores[2] = Hsl(hue + 22, sat * 0.95, 0.56);
        _ceuTopo = Hsl(hue, sat * 0.55, 0.035);    // céu quase preto, puxado para a mesma cor
        _ceuBase = Hsl(hue, sat * 0.55, 0.075);
    }

    static double SatOf(int r, int g, int b)
    {
        double max = Math.Max(r, Math.Max(g, b)) / 255.0, min = Math.Min(r, Math.Min(g, b)) / 255.0, l = (max + min) / 2;
        return max - min < 1e-6 ? 0 : (max - min) / (1 - Math.Abs(2 * l - 1));
    }

    static double HueOf(int r, int g, int b)
    {
        double R = r / 255.0, G = g / 255.0, B = b / 255.0;
        double max = Math.Max(R, Math.Max(G, B)), min = Math.Min(R, Math.Min(G, B)), d = max - min;
        if (d < 1e-6) return 200;
        double h = max == R ? (G - B) / d % 6 : max == G ? (B - R) / d + 2 : (R - G) / d + 4;
        return (h * 60 + 360) % 360;
    }

    static (double, double, double) Hsl(double h, double s, double l)
    {
        h = (h % 360 + 360) % 360;
        double c = (1 - Math.Abs(2 * l - 1)) * s, x = c * (1 - Math.Abs(h / 60 % 2 - 1)), m = l - c / 2;
        var (r, g, b) = h < 60 ? (c, x, 0.0) : h < 120 ? (x, c, 0.0) : h < 180 ? (0.0, c, x)
            : h < 240 ? (0.0, x, c) : h < 300 ? (x, 0.0, c) : (c, 0.0, x);
        return ((r + m) * 255, (g + m) * 255, (b + m) * 255);
    }

    static nint FindProgman()
    {
        nint found = 0;
        EnumWindows((h, l) => { if (Win.ClassName(h) == "Progman") { found = h; return 0; } return 1; }, 0);
        return found;
    }

    static nint FindWorkerW(nint progman) => FindChild(progman, "WorkerW");

    static nint FindChild(nint parent, string cls)
    {
        nint found = 0;
        EnumChildWindows(parent, (h, l) => { if (GetParent(h) == parent && Win.ClassName(h) == cls) { found = h; return 0; } return 1; }, 0);
        return found;
    }
}
