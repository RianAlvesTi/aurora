using Microsoft.Win32;
using static AuroraAjudante.Win;

namespace AuroraAjudante;

/// <summary>
/// O Alt+Tab da Aurora. Escuta só o Alt+Tab (e Esc/setas/Enter enquanto ele está aberto) com o gancho
/// de teclado oficial do Windows: nada é injetado em outros programas e nenhuma tecla é guardada.
/// As janelas aparecem "ao vivo" com as miniaturas do próprio Windows (DWM).
/// Parado, não gasta processador nenhum: só acorda quando você aperta Alt+Tab.
/// </summary>
sealed unsafe class Troca
{
    public const string ClassName = "AuroraAjudante";
    const uint MsgOpen = WM_APP + 1, MsgStep = WM_APP + 2, MsgCommit = WM_APP + 3, MsgCancel = WM_APP + 4;
    /// <summary>O painel avisa que mudou o que está ligado (Alt+Tab, papel animado, velocidade).</summary>
    const uint MsgReload = WM_APP + 20;
    const nint TimerAnim = 1, TimerDemo = 2, TimerPapel = 3, TimerCor = 4, TimerHorario = 5;
    readonly uint _msgTaskbarCreated = RegisterWindowMessageW("TaskbarCreated");
    const int FrameMs = 12;

    enum Estilo { Fileira, Carrossel, Pilha, Grade, Arco, Roda, Icones, Destaque, Circulo, CirculoCentro }

    sealed class Item
    {
        public nint Hwnd;
        public string Title = "";
        public nint Icon;
        public bool OwnIcon;   // ícone grande tirado do programa: precisa ser devolvido ao fechar
        public nint Thumb;
        public double Aspect = 16.0 / 10.0;
        public RECT Rect;
        public byte Opacity;
        public double Depth;
        public bool Visible;
    }

    // Os delegates ficam guardados aqui para o coletor de lixo não apagá-los.
    readonly WndProc _wndProc;
    readonly HookProc _hookProc;
    readonly EnumProc _enumProc;

    nint _hwnd, _hook;
    bool _open;
    Estilo _estilo;
    readonly List<Item> _items = [];
    readonly List<Item> _order = [];   // ordem de desenho das miniaturas (de trás para a frente)
    RECT _mon;                        // monitor em uso (coordenadas da tela)
    int _sel;                         // escolhido (0..N-1)
    double _pos, _target;             // posição animada (pode passar de N no carrossel e na pilha)
    double _intro;                    // 0 → 1 na hora de abrir
    long _animStart;
    double _animFrom;
    uint _accent = Rgb(96, 205, 255);
    nint _fontTitle;
    RECT _hl;                         // moldura animada do estilo "Só ícones"
    RECT _panel;                      // fundo do estilo "Só ícones"
    double _ringCx, _ringCy, _ringR, _ringBand;   // círculo dos estilos Círculo (em relação ao monitor)
    POINT _cursorAntes;               // onde o mouse estava antes de ir para o meio do círculo
    bool _moveuCursor;
    POINT _ultimoMouse;
    string _fundo = "Escuro";

    bool EhCirculo => _estilo is Estilo.Circulo or Estilo.CirculoCentro;

    /// <summary>Estilo da demonstração; quando tem valor, o ajudante não escuta o teclado.</summary>
    public string? Demo { get; init; }
    /// <summary>Teste do papel animado por alguns segundos (só para testes).</summary>
    public int PapelTeste { get; init; }
    readonly Papel _papel = new();
    readonly Horario _horario = new();
    readonly Busca _busca = new();
    int _demoSteps;

    public Troca()
    {
        _wndProc = WndProcImpl;
        _hookProc = HookImpl;
        _enumProc = EnumImpl;
    }

    public int Run()
    {
        var inst = GetModuleHandleW(0);
        fixed (char* cls = ClassName)
        {
            var wc = new WNDCLASSEX
            {
                cbSize = (uint)sizeof(WNDCLASSEX),
                lpfnWndProc = System.Runtime.InteropServices.Marshal.GetFunctionPointerForDelegate(_wndProc),
                hInstance = inst,
                hCursor = LoadCursorW(0, 32512),
                lpszClassName = (nint)cls,
            };
            RegisterClassExW(ref wc);
        }
        _hwnd = CreateWindowExW(WS_EX_TOOLWINDOW | WS_EX_TOPMOST | WS_EX_NOACTIVATE,
            ClassName, "Aurora Alt+Tab", WS_POPUP, 0, 0, 10, 10, 0, 0, inst, 0);
        int round = 1; // sem cantos arredondados na janela de tela cheia
        DwmSetWindowAttribute(_hwnd, 33, ref round, 4);

        if (PapelTeste > 0)
        {
            _papel.TestPhoto = Environment.GetEnvironmentVariable("AURORA_PAPEL_FOTO");
            _papel.Start();
            SetTimer(_hwnd, TimerDemo, (uint)(PapelTeste * 1000), 0);
        }
        else if (Demo == null)
        {
            if (!AplicarPreferencias()) return 0; // nada ligado: não precisa ficar aberto
            TrimMemory();
        }
        else
        {
            PostMessageW(_hwnd, MsgOpen, 1, 0);
            SetTimer(_hwnd, TimerDemo, 900, 0);
        }

        while (GetMessageW(out var m, 0, 0, 0) > 0)
        {
            TranslateMessage(ref m);
            DispatchMessageW(ref m);
        }
        if (_hook != 0) UnhookWindowsHookEx(_hook);
        return 0;
    }

    // ------------------------------------------------------------------ teclado

    nint HookImpl(int code, nint w, nint l)
    {
        if (code >= 0)
        {
            var k = (KBDLLHOOKSTRUCT*)l;
            if ((k->flags & LLKHF_INJECTED) == 0)
            {
                uint vk = k->vkCode;
                bool down = w == WM_KEYDOWN || w == WM_SYSKEYDOWN;
                bool alt = (k->flags & LLKHF_ALTDOWN) != 0;
                bool shift = GetAsyncKeyState((int)VK_SHIFT) < 0;

                if (vk == VK_TAB && alt && GetAsyncKeyState((int)VK_CONTROL) >= 0)
                {
                    if (down) PostMessageW(_hwnd, _open ? MsgStep : MsgOpen, shift ? -1 : 1, 0);
                    return 1; // o Windows não abre o Alt+Tab dele
                }
                if (_open)
                {
                    if (down && vk == VK_ESCAPE) { PostMessageW(_hwnd, MsgCancel, 0, 0); return 1; }
                    if (down && (vk == VK_LEFT || vk == VK_UP)) { PostMessageW(_hwnd, MsgStep, -1, 0); return 1; }
                    if (down && (vk == VK_RIGHT || vk == VK_DOWN)) { PostMessageW(_hwnd, MsgStep, 1, 0); return 1; }
                    if (down && vk == VK_RETURN) { PostMessageW(_hwnd, MsgCommit, 0, 0); return 1; }
                    if (!down && (vk == VK_LMENU || vk == VK_RMENU || vk == VK_MENU))
                        PostMessageW(_hwnd, MsgCommit, 0, 0); // soltou o Alt: vai para a janela escolhida
                }
            }
        }
        return CallNextHookEx(0, code, w, l);
    }

    // ------------------------------------------------------------------ janela

    nint WndProcImpl(nint h, uint m, nint w, nint l)
    {
        switch (m)
        {
            case MsgOpen: Open((int)w); return 0;
            case MsgStep: Step((int)w); return 0;
            case MsgCommit: Close(true); return 0;
            case MsgCancel: Close(false); return 0;
            case WM_TIMER:
                if (w == TimerAnim) Tick();
                else if (w == TimerPapel) _papel.Check();
                else if (w == TimerCor) { KillTimer(h, TimerCor); _papel.Reload(); }
                else if (w == TimerHorario) _horario.Conferir();
                else if (w == TimerDemo && PapelTeste > 0) DestroyWindow(h);
                else if (w == TimerDemo)
                {
                    if (++_demoSteps <= 3) Step(1);
                    else { Close(false); DestroyWindow(h); }
                }
                return 0;
            case WM_LBUTTONDOWN:
            {
                int x = (short)(l & 0xFFFF), y = (short)((l >> 16) & 0xFFFF);
                for (int i = _order.Count - 1; i >= 0; i--)
                {
                    var it = _order[i];
                    if (it.Visible && x >= it.Rect.Left && x < it.Rect.Right && y >= it.Rect.Top && y < it.Rect.Bottom)
                    {
                        _sel = _items.IndexOf(it);
                        Close(true);
                        break;
                    }
                }
                return 0;
            }
            case WM_MOUSEACTIVATE: return MA_NOACTIVATE;
            case WM_ERASEBKGND: return 1;
            case WM_PAINT: Paint(); ValidateRect(h, 0); return 0;
            case WM_CLOSE: DestroyWindow(h); return 0;
            case var _ when m == _msgTaskbarCreated && _msgTaskbarCreated != 0:
                // O Explorador acabou de reiniciar: monta o papel animado de novo daqui a pouco.
                if (_papelLigado) SetTimer(h, TimerPapel, 1500, 0);
                return 0;
            case 0x0320: // WM_DWMCOLORIZATIONCOLORCHANGED: a pessoa trocou a cor de destaque
                if (_papelLigado) SetTimer(h, TimerCor, 600, 0); // espera o Windows terminar de gravar a cor nova
                return 0;
            case MsgReload:
                if (!AplicarPreferencias()) DestroyWindow(h);
                else { _papel.Reload(); _horario.Recarregar(); }
                return 0;
            case 0x001E: // WM_TIMECHANGE: o relógio do Windows mudou
            case 0x0218: // WM_POWERBROADCAST: o PC voltou da suspensão
                _horario.Conferir();
                break;
            case WM_DESTROY: _papel.Stop(); _busca.Desligar(); PostQuitMessage(0); return 0;
        }
        return DefWindowProcW(h, m, w, l);
    }

    // ------------------------------------------------------------------ abrir, andar, fechar

    void Open(int dir)
    {
        if (_open) { Step(dir); return; }
        _estilo = Demo != null && Enum.TryParse<Estilo>(Demo, true, out var d) ? d : LerEstilo();
        _accent = LerCorDeDestaque();

        // Janelas na ordem do Windows (a de cima primeiro), como no Alt+Tab normal.
        _items.Clear();
        EnumWindows(_enumProc, 0);
        if (_items.Count == 0) return;

        // Monitor onde está o mouse.
        GetCursorPos(out var p);
        var mi = new MONITORINFO { cbSize = (uint)sizeof(MONITORINFO) };
        GetMonitorInfoW(MonitorFromPoint(p, 2), ref mi);
        _mon = mi.rcMonitor;

        _sel = _items.Count == 1 ? 0 : (dir < 0 ? _items.Count - 1 : 1);
        _pos = _target = _sel;
        _intro = 0;

        if (_fontTitle != 0) DeleteObject(_fontTitle);
        _fontTitle = CreateFontW(-(int)(_mon.Height * 0.026), 0, 0, 0, 600, 0, 0, 0, 1, 0, 0, 5, 0, "Segoe UI Variable Display");

        foreach (var it in _items)
        {
            if (DwmRegisterThumbnail(_hwnd, it.Hwnd, out it.Thumb) != 0) it.Thumb = 0;
            it.Aspect = AspectOf(it);
            (it.Icon, it.OwnIcon) = IconOf(it.Hwnd);
        }
        _order.Clear();
        _order.AddRange(_items);

        _fundo = LerFundo();
        AplicarFundo();
        Layout();
        SetWindowPos(_hwnd, -1, _mon.Left, _mon.Top, _mon.Width, _mon.Height, SWP_NOACTIVATE | SWP_SHOWWINDOW);
        ShowWindow(_hwnd, SW_SHOWNOACTIVATE);
        _open = true;

        // Nos estilos em círculo o mouse vai para o meio: é só apontar para escolher.
        if (EhCirculo && Demo == null)
        {
            GetCursorPos(out _cursorAntes);
            SetCursorPos(_mon.Left + (int)_ringCx, _mon.Top + (int)_ringCy);
            GetCursorPos(out _ultimoMouse);
            _moveuCursor = true;
        }

        // Uma tecla "vazia" para o programa da frente não abrir o menu dele quando o Alt for solto.
        keybd_event(0xE8, 0, 0, 0);
        keybd_event(0xE8, 0, 2, 0);

        Layout();
        StartAnim();
    }

    void Step(int dir)
    {
        if (!_open || _items.Count == 0) return;
        int n = _items.Count;
        _sel = ((_sel + dir) % n + n) % n;
        if (_estilo is Estilo.Carrossel or Estilo.Pilha or Estilo.Roda || EhCirculo) _target += dir; // gira sem dar a volta para trás
        else _target = _sel;
        StartAnim();
    }

    void Close(bool activate)
    {
        if (!_open) return;
        _open = false;
        KillTimer(_hwnd, TimerAnim);
        ShowWindow(_hwnd, SW_HIDE);
        if (_moveuCursor) { SetCursorPos(_cursorAntes.X, _cursorAntes.Y); _moveuCursor = false; }
        foreach (var it in _items)
        {
            if (it.Thumb != 0) { DwmUnregisterThumbnail(it.Thumb); it.Thumb = 0; }
            if (it.OwnIcon && it.Icon != 0) { DestroyIcon(it.Icon); it.Icon = 0; }
        }

        if (activate && _sel >= 0 && _sel < _items.Count)
        {
            var h = _items[_sel].Hwnd;
            if (IsWindow(h) != 0)
            {
                if (IsIconic(h) != 0) ShowWindow(h, SW_RESTORE);
                if (SetForegroundWindow(h) == 0 || GetForegroundWindow() != h) SwitchToThisWindow(h, 1);
            }
        }
        _items.Clear();
        _order.Clear();
        TrimMemory();
    }

    // ------------------------------------------------------------------ animação

    void StartAnim()
    {
        _animFrom = _pos;
        _animStart = Environment.TickCount64;
        SetTimer(_hwnd, TimerAnim, FrameMs, 0);
        Tick();
    }

    void Tick()
    {
        if (!_open) { KillTimer(_hwnd, TimerAnim); return; }
        if (MouseNoCirculo()) return; // escolheu outra apontando: a animação recomeça
        double t = Math.Clamp((Environment.TickCount64 - _animStart) / 170.0, 0, 1);
        double e = 1 - Math.Pow(1 - t, 3); // começa rápido e chega devagar
        _pos = _animFrom + (_target - _animFrom) * e;
        _intro = Math.Min(1, _intro + FrameMs / 150.0);
        Layout();
        InvalidateRect(_hwnd, 0, 0);
        // Segurança: se o Alt já foi solto e a mensagem se perdeu, termina aqui.
        if (Demo == null && GetAsyncKeyState((int)VK_MENU) >= 0 && Environment.TickCount64 - _animStart > 250) { Close(true); return; }
        if (t >= 1 && _intro >= 1)
        {
            KillTimer(_hwnd, TimerAnim);
            SetTimer(_hwnd, TimerAnim, EhCirculo ? 30u : 120u, 0); // só confere o Alt (e o mouse, no círculo), sem desenhar
            _animStart = Environment.TickCount64 - 1000;
            _animFrom = _pos = _target;
        }
    }

    // ------------------------------------------------------------------ posições de cada estilo

    void Layout()
    {
        int n = _items.Count;
        double W = _mon.Width, H = _mon.Height;
        double intro = 0.92 + 0.08 * (1 - Math.Pow(1 - _intro, 3));

        for (int i = 0; i < n; i++)
        {
            var it = _items[i];
            double cx, cy, boxW, boxH, s, op, depth;
            bool vis = true;
            switch (_estilo)
            {
                case Estilo.Carrossel:
                {
                    double r = Wrap(i - _pos, n);
                    double th = 2 * Math.PI * r / Math.Max(n, 3);
                    depth = Math.Cos(th);
                    double f = (depth + 1) / 2;
                    cx = W / 2 + W * 0.31 * Math.Sin(th);
                    cy = H * 0.40 + H * 0.11 * depth;
                    s = 0.40 + 0.60 * Math.Pow(f, 1.4);
                    op = 70 + 185 * f;
                    boxW = W * 0.34; boxH = H * 0.38;
                    break;
                }
                case Estilo.Pilha:
                {
                    double k = ((i - _pos) % n + n) % n;
                    if (k > n - 1) k -= n; // a carta da frente saindo
                    boxW = W * 0.44; boxH = H * 0.48;
                    if (k >= 0)
                    {
                        s = Math.Pow(0.86, k);
                        cx = W * 0.42 + k * W * 0.055;
                        cy = H * 0.50 - k * H * 0.062;
                        op = 255 - Math.Min(k, 6) * 30;
                        depth = -k;
                        vis = k <= 7;
                    }
                    else
                    {
                        double t = -k;
                        s = 1 + 0.08 * t;
                        cx = W * 0.42 - t * W * 0.25;
                        cy = H * 0.50 + t * H * 0.14;
                        op = 255 * (1 - t);
                        depth = 1;
                    }
                    break;
                }
                case Estilo.Grade:
                {
                    var (cols, rows, cellW, cellH, x0, y0) = Grid(n, W, H);
                    int c = i % cols, row = i / cols;
                    cx = x0 + (c + 0.5) * cellW;
                    cy = y0 + (row + 0.5) * cellH;
                    boxW = cellW * 0.84; boxH = cellH * 0.80;
                    s = 1;
                    op = i == _sel ? 255 : 215;
                    depth = 0;
                    break;
                }
                case Estilo.Arco:
                {
                    double r = i - _pos, a = Math.Abs(r);
                    double phi = r * 0.34, R = H * 1.10;
                    cx = W / 2 + R * Math.Sin(phi);
                    cy = H * 0.42 + R * (1 - Math.Cos(phi));
                    s = Math.Max(0.45, 1 - 0.16 * a);
                    op = 255 - Math.Min(a, 4.5) * 38;
                    depth = -a;
                    vis = a <= 3.3;
                    boxW = W * 0.30; boxH = H * 0.34;
                    break;
                }
                case Estilo.Roda:
                {
                    double r = Wrap(i - _pos, n);
                    double th = 2 * Math.PI * r / Math.Max(n, 3);
                    depth = Math.Cos(th);
                    double f = (depth + 1) / 2;
                    cx = W / 2;
                    cy = H * 0.40 + H * 0.22 * Math.Sin(th);
                    s = 0.38 + 0.62 * Math.Pow(f, 1.4);
                    op = 60 + 195 * f;
                    boxW = W * 0.42; boxH = H * 0.36;
                    break;
                }
                case Estilo.Destaque:
                {
                    double r = i - _pos, a = Math.Abs(r), t = Math.Min(a, 1);
                    double lcx = W * 0.82, lcy = H * 0.44 + r * H * 0.16;
                    cx = W * 0.37 + (lcx - W * 0.37) * t;
                    cy = H * 0.44 + (lcy - H * 0.44) * t;
                    boxW = W * 0.58 + (W * 0.17 - W * 0.58) * t;
                    boxH = H * 0.62 + (H * 0.13 - H * 0.62) * t;
                    s = 1;
                    op = a <= 3.2 ? 255 : 255 * Math.Max(0, 1 - (a - 3.2));
                    depth = -t;
                    vis = a <= 4.2;
                    break;
                }
                case Estilo.Icones:
                {
                    double cell = Math.Min(H * 0.14, W * 0.86 / n), size = cell * 0.70;
                    double x0 = W / 2 - n * cell / 2, cyI = H * 0.44;
                    double ic = (i + 0.5) * cell + x0;
                    int sz = (int)(size * intro);
                    it.Rect = new RECT((int)ic - sz / 2, (int)cyI - sz / 2, (int)ic - sz / 2 + sz, (int)cyI - sz / 2 + sz);
                    it.Opacity = 255; it.Depth = 0; it.Visible = true;
                    double hx = x0 + (_pos + 0.5) * cell;
                    int hs = (int)(cell * 0.92);
                    _hl = new RECT((int)hx - hs / 2, (int)cyI - hs / 2, (int)hx - hs / 2 + hs, (int)cyI - hs / 2 + hs);
                    int pw = (int)(n * cell + cell * 0.4), ph = (int)(cell * 1.35);
                    _panel = new RECT((int)(W / 2) - pw / 2, (int)cyI - ph / 2, (int)(W / 2) - pw / 2 + pw, (int)cyI - ph / 2 + ph);
                    continue;
                }
                case Estilo.Circulo:
                case Estilo.CirculoCentro:
                {
                    bool centro = _estilo == Estilo.CirculoCentro;
                    double R = H * (centro ? 0.32 : 0.31);
                    _ringCx = W / 2; _ringCy = H * (centro ? 0.46 : 0.47); _ringR = R;
                    double slot = 2 * Math.PI / Math.Max(n, 1);
                    double baseH = Math.Min(H * (centro ? 0.13 : 0.18), 2 * Math.PI * R / Math.Max(n, 5) * (centro ? 0.62 : 0.66));
                    _ringBand = baseH * 0.80;
                    double ang = -Math.PI / 2 + slot * i;          // começa em cima e segue o relógio
                    double rx = _ringCx + R * Math.Cos(ang), ry = _ringCy + R * Math.Sin(ang);
                    double c = Math.Max(0, 1 - Math.Abs(Wrap(i - _pos, n)));   // 1 = é a escolhida agora
                    if (centro)
                    {
                        double e2 = c * c * (3 - 2 * c);           // a escolhida desliza para o meio
                        cx = rx + (_ringCx - rx) * e2; cy = ry + (_ringCy - ry) * e2;
                        boxW = baseH * 1.5 + (R * 1.05 - baseH * 1.5) * e2;
                        boxH = baseH + (R * 0.72 - baseH) * e2;
                        s = 1;
                    }
                    else
                    {
                        cx = rx; cy = ry;
                        boxW = baseH * 1.65; boxH = baseH;
                        s = 1 + 0.22 * c;                           // a escolhida cresce e fica por cima
                    }
                    op = 195 + 60 * c;
                    depth = c;
                    break;
                }
                default: // Fileira
                {
                    double r = i - _pos, a = Math.Abs(r);
                    s = a < 1 ? 1 - 0.38 * a : Math.Max(0.40, 0.62 - 0.05 * (a - 1));
                    double off = a < 1 ? a * W * 0.27 : W * 0.27 + (a - 1) * W * 0.10;
                    cx = W / 2 + Math.Sign(r) * off;
                    cy = H * 0.44;
                    op = 255 - Math.Min(a, 4) * 40;
                    depth = -a;
                    vis = a <= 4.6;
                    boxW = W * 0.40; boxH = H * 0.44;
                    break;
                }
            }
            s *= intro;
            double bw = boxW * s, bh = boxH * s;
            double tw = bw, th2 = bw / it.Aspect;
            if (th2 > bh) { th2 = bh; tw = bh * it.Aspect; }
            it.Rect = new RECT((int)(cx - tw / 2), (int)(cy - th2 / 2), (int)(cx + tw / 2), (int)(cy + th2 / 2));
            it.Opacity = (byte)Math.Clamp(op * Math.Min(1, _intro * 1.4), 0, 255);
            it.Depth = depth;
            it.Visible = vis && it.Opacity > 4;
        }

        // Miniaturas desenhadas de trás para a frente: se a ordem mudou, registra de novo nessa ordem.
        var sorted = _items.OrderBy(x => x.Depth).ToList();
        if (!sorted.SequenceEqual(_order))
        {
            foreach (var it in _order) if (it.Thumb != 0) { DwmUnregisterThumbnail(it.Thumb); it.Thumb = 0; }
            foreach (var it in sorted) if (DwmRegisterThumbnail(_hwnd, it.Hwnd, out it.Thumb) != 0) it.Thumb = 0;
            _order.Clear();
            _order.AddRange(sorted);
        }

        foreach (var it in _items)
        {
            if (it.Thumb == 0) continue;
            var p = new DWM_THUMBNAIL_PROPERTIES
            {
                dwFlags = DWM_TNP_RECTDESTINATION | DWM_TNP_OPACITY | DWM_TNP_VISIBLE | DWM_TNP_SOURCECLIENTAREAONLY,
                rcDestination = it.Rect,
                opacity = it.Opacity,
                fVisible = it.Visible && _estilo != Estilo.Icones ? 1 : 0,
                fSourceClientAreaOnly = 0,
            };
            DwmUpdateThumbnailProperties(it.Thumb, ref p);
        }
    }

    static (int cols, int rows, double cellW, double cellH, double x0, double y0) Grid(int n, double W, double H)
    {
        int cols = Math.Clamp((int)Math.Ceiling(Math.Sqrt(n * 1.7)), 1, 7);
        int rows = (int)Math.Ceiling(n / (double)cols);
        double cellW = W * 0.86 / cols;
        double cellH = Math.Min(H * 0.70 / rows, cellW * 0.68);
        cellW = Math.Min(cellW, cellH / 0.68);
        double x0 = (W - cellW * cols) / 2, y0 = (H * 0.86 - cellH * rows) / 2;
        return (cols, rows, cellW, cellH, x0, y0);
    }

    static double Wrap(double r, int n)
    {
        r %= n;
        if (r < -n / 2.0) r += n;
        if (r >= n / 2.0) r -= n;
        return r;
    }

    // ------------------------------------------------------------------ desenho (fundo, cartões, nome)

    void Paint()
    {
        int W = _mon.Width, H = _mon.Height;
        var screen = GetDC(_hwnd);
        var dc = CreateCompatibleDC(screen);
        var bi = new BITMAPINFOHEADER { biSize = (uint)sizeof(BITMAPINFOHEADER), biWidth = W, biHeight = -H, biPlanes = 1, biBitCount = 32 };
        var bmp = CreateDIBSection(screen, ref bi, 0, out nint bits, 0, 0);
        var oldBmp = SelectObject(dc, bmp);

        var bg = CreateSolidBrush(Rgb(16, 17, 22));
        var full = new RECT(0, 0, W, H);
        FillRect(dc, ref full, bg);
        DeleteObject(bg);

        if (EhCirculo && _items.Count > 0) PintarRoda(dc);

        // Cartão escuro com o ícone, por baixo de cada miniatura (aparece em janelas minimizadas).
        bool soIcones = _estilo == Estilo.Icones;
        var card = CreateSolidBrush(Rgb(38, 40, 48));
        var noPen = GetStockObject(8); // NULL_PEN
        var oldPen = SelectObject(dc, noPen);
        var oldBrush = SelectObject(dc, card);
        if (soIcones)
        {
            RoundRect(dc, _panel.Left, _panel.Top, _panel.Right, _panel.Bottom, 36, 36);
            var hl = CreateSolidBrush(Rgb(62, 65, 76));
            SelectObject(dc, hl);
            RoundRect(dc, _hl.Left, _hl.Top, _hl.Right, _hl.Bottom, 24, 24);
            SelectObject(dc, card);
            DeleteObject(hl);
            foreach (var it in _items)
                if (it.Icon != 0) DrawIconEx(dc, it.Rect.Left, it.Rect.Top, it.Icon, it.Rect.Width, it.Rect.Height, 0, 0, 3);
        }
        foreach (var it in _order)
        {
            if (!it.Visible || soIcones) continue;
            var r = it.Rect;
            RoundRect(dc, r.Left, r.Top, r.Right, r.Bottom, 18, 18);
            int ic = Math.Max(24, Math.Min(r.Width, r.Height) / 3);
            if (it.Icon != 0) DrawIconEx(dc, r.Left + (r.Width - ic) / 2, r.Top + (r.Height - ic) / 2, it.Icon, ic, ic, 0, 0, 3);
        }
        SelectObject(dc, oldBrush);
        SelectObject(dc, oldPen);
        DeleteObject(card);

        // Moldura colorida na escolhida (na grade é o que mostra qual está escolhida).
        if (_sel >= 0 && _sel < _items.Count)
        {
            var it = _items[_sel];
            int pad = Math.Max(6, H / 160);
            var moldura = soIcones ? _hl : it.Rect;
            if (soIcones) pad = 0;
            var pen = CreatePen(0, Math.Max(3, H / 300), _accent);
            oldPen = SelectObject(dc, pen);
            oldBrush = SelectObject(dc, GetStockObject(5)); // NULL_BRUSH
            RoundRect(dc, moldura.Left - pad, moldura.Top - pad, moldura.Right + pad, moldura.Bottom + pad, 24, 24);
            SelectObject(dc, oldBrush);
            SelectObject(dc, oldPen);
            DeleteObject(pen);

            // Nome da janela escolhida, com o ícone.
            SetBkMode(dc, 1);
            SetTextColor(dc, Rgb(240, 240, 244));
            var oldFont = SelectObject(dc, _fontTitle);
            int ty = _estilo == Estilo.Grade ? (int)(H * 0.88) : soIcones ? _panel.Bottom + (int)(H * 0.07) : (int)(H * 0.80);
            int th = (int)(H * 0.05);
            int icon = (int)(H * 0.034);
            var tr = new RECT((int)(W * 0.15), ty, (int)(W * 0.85), ty + th);
            if (_estilo == Estilo.Circulo)
            {
                // Nome no miolo do círculo, logo abaixo do mouse.
                double miolo = _ringR - _ringBand;
                ty = (int)(_ringCy + H * 0.035);
                tr = new RECT((int)(_ringCx - miolo * 0.85), ty, (int)(_ringCx + miolo * 0.85), ty + th);
            }
            else if (_estilo == Estilo.CirculoCentro)
            {
                ty = (int)(_ringCy + _ringR + _ringBand + H * 0.012);
                tr = new RECT((int)(W * 0.15), ty, (int)(W * 0.85), ty + th);
            }
            if (it.Icon != 0 && !soIcones && _estilo != Estilo.CirculoCentro) DrawIconEx(dc, W / 2 - icon / 2, ty - icon - (int)(H * 0.012), it.Icon, icon, icon, 0, 0, 3);
            DrawTextW(dc, it.Title, it.Title.Length, ref tr, 0x1 | 0x4 | 0x20 | 0x8000);
            SelectObject(dc, oldFont);
        }

        // Fundo fosco/transparente: onde só tem fundo fica "vazado" (mostra o efeito), o resto fica opaco.
        if (_fundo != "Escuro" && bits != 0)
        {
            uint* px = (uint*)bits;
            uint key = px[0] & 0xFFFFFF;
            for (int k = 0, total = W * H; k < total; k++)
                px[k] = (px[k] & 0xFFFFFF) == key ? 0 : px[k] | 0xFF000000;
        }
        BitBlt(screen, 0, 0, W, H, dc, 0, 0, 0x00CC0020);
        SelectObject(dc, oldBmp);
        DeleteObject(bmp);
        DeleteDC(dc);
        ReleaseDC(_hwnd, screen);
    }

    // ------------------------------------------------------------------ quais janelas entram

    int EnumImpl(nint h, nint l)
    {
        if (h == _hwnd || IsWindowVisible(h) == 0) return 1;
        long ex = GetWindowLongPtrW(h, GWL_EXSTYLE);
        bool appWin = (ex & WS_EX_APPWINDOW) != 0;
        if (!appWin && GetWindow(h, GW_OWNER) != 0) return 1;
        if (!appWin && (ex & WS_EX_TOOLWINDOW) != 0) return 1;
        if ((ex & WS_EX_NOACTIVATE) != 0) return 1;
        if (DwmGetWindowAttribute(h, 14, out int cloaked, 4) == 0 && cloaked != 0) return 1; // escondida / outra área de trabalho
        var title = WindowText(h);
        if (title.Length == 0) return 1;
        var cls = Win.ClassName(h);
        if (cls is "Progman" or "WorkerW" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd") return 1;
        _items.Add(new Item { Hwnd = h, Title = title });
        return 1;
    }

    static double AspectOf(Item it)
    {
        if (IsIconic(it.Hwnd) != 0)
        {
            var wp = new WINDOWPLACEMENT { length = (uint)sizeof(WINDOWPLACEMENT) };
            if (GetWindowPlacement(it.Hwnd, ref wp) != 0 && wp.normal.Width > 0 && wp.normal.Height > 0)
                return wp.normal.Width / (double)wp.normal.Height;
            return 16.0 / 10.0;
        }
        if (it.Thumb != 0 && DwmQueryThumbnailSourceSize(it.Thumb, out var sz) == 0 && sz.cx > 0 && sz.cy > 0)
            return sz.cx / (double)sz.cy;
        return 16.0 / 10.0;
    }

    static (nint, bool) IconOf(nint h)
    {
        // Primeiro o ícone grande (256) do próprio programa: fica nítido em qualquer tamanho.
        var exe = ExePath(h);
        if (exe.Length > 0 && !exe.EndsWith("ApplicationFrameHost.exe", StringComparison.OrdinalIgnoreCase)
            && SHDefExtractIconW(exe, 0, 0, out var big, out var small, 256 | (16 << 16)) == 0 && big != 0)
        {
            if (small != 0) DestroyIcon(small);
            return (big, true);
        }
        return (SmallIconOf(h), false);
    }

    static nint SmallIconOf(nint h)
    {
        SendMessageTimeoutW(h, WM_GETICON, 1, 0, 0x2 /*ABORTIFHUNG*/, 40, out var icon);
        if (icon == 0) icon = GetClassLongPtrW(h, GCLP_HICON);
        if (icon == 0) SendMessageTimeoutW(h, WM_GETICON, 2, 0, 0x2, 40, out icon);
        if (icon == 0) icon = GetClassLongPtrW(h, GCLP_HICONSM);
        if (icon == 0) icon = LoadIconW(0, 32512);
        return icon;
    }

    // ------------------------------------------------------------------ preferências (o painel grava)

    /// <summary>Liga ou desliga cada parte conforme o painel gravou. Devolve false se nada está ligado.</summary>
    // ------------------------------------------------------------------ círculo: desenho e mouse

    /// <summary>Gomos escuros em volta e o gomo da escolhida na cor de destaque (anda junto com a animação).</summary>
    void PintarRoda(nint dc)
    {
        int n = _items.Count;
        double slot = 2 * Math.PI / n, gap = n > 1 ? Math.Min(0.035, slot * 0.08) : 0;
        double r0 = _ringR - _ringBand, r1 = _ringR + _ringBand;
        var oldPen = SelectObject(dc, GetStockObject(8)); // sem contorno
        var gomo = CreateSolidBrush(Rgb(32, 34, 43));
        var oldBrush = SelectObject(dc, gomo);
        if (n == 1) Ellipse(dc, (int)(_ringCx - r1), (int)(_ringCy - r1), (int)(_ringCx + r1), (int)(_ringCy + r1));
        else
            for (int k = 0; k < n; k++)
            {
                double a = -Math.PI / 2 + slot * k;
                Setor(dc, _ringCx, _ringCy, r0, r1, a - slot / 2 + gap, a + slot / 2 - gap);
            }

        var destaque = CreateSolidBrush(_accent);
        SelectObject(dc, destaque);
        double aSel = -Math.PI / 2 + slot * _pos;
        if (n > 1) Setor(dc, _ringCx, _ringCy, r0 - _ringBand * 0.06, r1 + _ringBand * 0.12, aSel - slot / 2 + gap, aSel + slot / 2 - gap);

        // Miolo: um disco mais escuro onde ficam o mouse e o nome.
        var miolo = CreateSolidBrush(Rgb(22, 23, 30));
        SelectObject(dc, miolo);
        double rm = r0 - _ringBand * 0.22;
        if (_estilo == Estilo.Circulo && rm > 10)
            Ellipse(dc, (int)(_ringCx - rm), (int)(_ringCy - rm), (int)(_ringCx + rm), (int)(_ringCy + rm));

        SelectObject(dc, oldBrush);
        SelectObject(dc, oldPen);
        DeleteObject(gomo); DeleteObject(destaque); DeleteObject(miolo);
    }

    static void Setor(nint dc, double cx, double cy, double r0, double r1, double a0, double a1)
    {
        int steps = Math.Clamp((int)((a1 - a0) / 0.04), 4, 150);
        POINT* pts = stackalloc POINT[2 * (steps + 1)];
        for (int j = 0; j <= steps; j++)
        {
            double a = a0 + (a1 - a0) * j / steps;
            pts[j] = new POINT { X = (int)(cx + r1 * Math.Cos(a)), Y = (int)(cy + r1 * Math.Sin(a)) };
            double b = a1 - (a1 - a0) * j / steps;
            pts[steps + 1 + j] = new POINT { X = (int)(cx + r0 * Math.Cos(b)), Y = (int)(cy + r0 * Math.Sin(b)) };
        }
        Polygon(dc, pts, 2 * (steps + 1));
    }

    /// <summary>Escolhe pelo mouse: a direção em que ele aponta a partir do meio. Devolve true se mudou.</summary>
    bool MouseNoCirculo()
    {
        if (!EhCirculo || !_moveuCursor || _items.Count < 2) return false;
        GetCursorPos(out var p);
        if (p.X == _ultimoMouse.X && p.Y == _ultimoMouse.Y) return false; // só escolhe quando o mouse se mexe (o Tab continua valendo)
        _ultimoMouse = p;
        double dx = p.X - (_mon.Left + _ringCx), dy = p.Y - (_mon.Top + _ringCy);
        double morta = (_ringR - _ringBand) * 0.35;
        if (dx * dx + dy * dy < morta * morta) return false;  // perto do meio: não escolhe nada
        int n = _items.Count;
        double ang = Math.Atan2(dy, dx) + Math.PI / 2;
        int k = (((int)Math.Round(ang / (2 * Math.PI) * n)) % n + n) % n;
        if (k == _sel) return false;
        _target += Wrap(k - _target, n);
        _sel = k;
        StartAnim();
        return true;
    }

    // ------------------------------------------------------------------ fundo (escuro, fosco, transparente...)

    static readonly string[] Fundos = ["Escuro", "Fosco", "Desfocado", "Transparente", "Destaque"];

    static string LerFundo()
    {
        var v = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Aurora", "AltTabFundo", null) as string;
        return v != null && Fundos.Contains(v) ? v : "Escuro";
    }

    void AplicarFundo()
    {
        // Cor no formato do Windows para este efeito: transparência, azul, verde, vermelho.
        uint escuroDestaque = ((_accent & 0xFF) * 45 / 100) | (((_accent >> 8) & 0xFF) * 45 / 100) << 8 | (((_accent >> 16) & 0xFF) * 45 / 100) << 16;
        var (estado, cor) = _fundo switch
        {
            "Fosco" => (4, 0xA8161110u),          // vidro fosco escuro (acrílico)
            "Desfocado" => (3, 0x50000000u),      // só desfoca o que está atrás
            "Transparente" => (2, 0x88000000u),   // escurece sem desfocar
            "Destaque" => (4, 0xB0000000u | escuroDestaque), // vidro fosco tingido com a cor de destaque
            _ => (0, 0u),
        };
        var ap = new ACCENT_POLICY { AccentState = estado, AccentFlags = 2, GradientColor = cor };
        var d = new WINCOMPATTRDATA { Attrib = 19 /*WCA_ACCENT_POLICY*/, Data = &ap, Size = sizeof(ACCENT_POLICY) };
        SetWindowCompositionAttribute(_hwnd, ref d);
    }

    bool _papelLigado;

    bool AplicarPreferencias()
    {
        bool altTab = LerLigado("AltTab", padrao: true);  // versões antigas só tinham o Alt+Tab
        bool papel = LerLigado("PapelAnimado", padrao: false);

        if (altTab && _hook == 0) _hook = SetWindowsHookExW(WH_KEYBOARD_LL, _hookProc, GetModuleHandleW(0), 0);
        if (!altTab && _hook != 0) { UnhookWindowsHookEx(_hook); _hook = 0; }
        bool busca = LerLigado("Busca", padrao: false);
        if (busca) _busca.Ligar(); else _busca.Desligar();
        bool horario = Horario.Ligado;
        if (horario) { _horario.Conferir(); SetTimer(_hwnd, TimerHorario, 60_000, 0); }
        else KillTimer(_hwnd, TimerHorario);
        _papelLigado = papel;
        if (papel) { _papel.Start(); SetTimer(_hwnd, TimerPapel, 2000, 0); }
        else { KillTimer(_hwnd, TimerPapel); _papel.Stop(); }
        return altTab || papel || horario || busca;
    }

    static bool LerLigado(string nome, bool padrao) =>
        Registry.GetValue(@"HKEY_CURRENT_USER\Software\Aurora", nome, null) is int v ? v != 0 : padrao;

    static Estilo LerEstilo()
    {
        var v = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Aurora", "AltTabEstilo", null) as string;
        return Enum.TryParse<Estilo>(v, true, out var e) ? e : Estilo.Fileira;
    }

    static uint LerCorDeDestaque()
    {
        if (Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\DWM", "AccentColor", null) is int abgr)
            return (uint)abgr & 0xFFFFFF; // já vem como azul-verde-vermelho, o formato do desenho
        return Rgb(96, 205, 255);
    }
}
