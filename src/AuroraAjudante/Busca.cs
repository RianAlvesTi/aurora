using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;
using static AuroraAjudante.Win;

namespace AuroraAjudante;

/// <summary>
/// Busca rápida da Aurora (Alt+Espaço): uma caixinha no meio da tela para abrir apps, configurações,
/// pastas e arquivos digitando, e para fazer contas. Roda numa linha de execução própria, com a sua janela.
/// Parada, não gasta processador: só acorda com o atalho. Nada do que você digita é guardado ou enviado;
/// só fica, neste PC, quantas vezes cada item foi aberto (para os mais usados aparecerem primeiro).
/// </summary>
sealed unsafe class Busca
{
    const string Classe = "AuroraBusca";
    const int HotkeyId = 1;
    const nint TimerCursor = 1, TimerIndice = 2;
    const int MaxResultados = 8;

    sealed record Item(string Titulo, string Tipo, string Alvo, string? IconeDe, string Chaves, int Peso, char Glifo = '\0');
    sealed record Resultado(Item Item, int Pontos);

    // Os delegates ficam guardados aqui para o coletor de lixo não apagá-los.
    readonly WndProc _wndProc;
    Thread? _thread;
    nint _hwnd;
    volatile bool _ligada;

    List<Item> _indice = [];
    long _indiceEm;
    readonly Dictionary<string, int> _uso = new(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string, nint> _icones = [];

    string _texto = "";
    List<Resultado> _res = [];
    int _sel;
    bool _cursorVisivel = true;
    double _esc = 1;                 // escala da tela (1 = 100%)
    nint _fTexto, _fTitulo, _fTipo, _fGlifo, _fGlifoPeq;
    uint _accent;

    public Busca() { _wndProc = WndProcImpl; }

    // ------------------------------------------------------------------ ligar e desligar

    public void Ligar()
    {
        if (_ligada) return;
        _ligada = true;
        _thread = new Thread(Rodar) { IsBackground = true, Name = "Busca" };
        _thread.SetApartmentState(ApartmentState.STA);
        _thread.Start();
    }

    public void Desligar()
    {
        if (!_ligada) return;
        _ligada = false;
        if (_hwnd != 0) PostMessageW(_hwnd, WM_CLOSE, 0, 0);
        _thread?.Join(2000);
        _thread = null;
    }

    void Rodar()
    {
        CoInitializeEx(0, 2 /*COINIT_APARTMENTTHREADED*/);
        var inst = GetModuleHandleW(0);
        fixed (char* cls = Classe)
        {
            var wc = new WNDCLASSEX
            {
                cbSize = (uint)sizeof(WNDCLASSEX),
                lpfnWndProc = Marshal.GetFunctionPointerForDelegate(_wndProc),
                hInstance = inst,
                hCursor = LoadCursorW(0, 32512),
                lpszClassName = (nint)cls,
            };
            RegisterClassExW(ref wc);
        }
        _hwnd = CreateWindowExW(WS_EX_TOOLWINDOW | WS_EX_TOPMOST, Classe, "Busca da Aurora", WS_POPUP, 0, 0, 10, 10, 0, 0, inst, 0);
        int round = 2; // cantos arredondados
        DwmSetWindowAttribute(_hwnd, 33, ref round, 4);
        CarregarUso();

        if (!Teste)
        {
            bool ok = RegisterHotKey(_hwnd, HotkeyId, 0x0001 /*MOD_ALT*/ | 0x4000 /*MOD_NOREPEAT*/, 0x20 /*VK_SPACE*/) != 0;
            Registry.SetValue(@"HKEY_CURRENT_USER\Software\Aurora", "BuscaErro",
                ok ? "" : "Outro programa já usa Alt+Espaço. Feche esse programa (ou desligue o atalho nele) e ligue a busca de novo.");
        }
        SetTimer(_hwnd, TimerIndice, 4000, 0); // monta a lista de apps logo depois de ligar, sem pressa

        while (GetMessageW(out var m, 0, 0, 0) > 0)
        {
            TranslateMessage(ref m);
            DispatchMessageW(ref m);
        }
        UnregisterHotKey(_hwnd, HotkeyId);
        LimparIcones();
        foreach (var f in new[] { _fTexto, _fTitulo, _fTipo, _fGlifo, _fGlifoPeq }) if (f != 0) DeleteObject(f);
        _hwnd = 0;
        CoUninitialize();
    }

    /// <summary>Teste: não registra o atalho (o ajudante de verdade pode estar com ele).</summary>
    public bool Teste { get; init; }
    string? _demo;

    /// <summary>Usado pelo painel ("Ver como fica") e pelos testes: abre a busca com um texto já digitado.</summary>
    public void Mostrar(string texto = "")
    {
        for (int i = 0; i < 100 && _hwnd == 0; i++) Thread.Sleep(20);
        _demo = texto;
        PostMessageW(_hwnd, WM_APP + 1, 0, 0);
    }

    // ------------------------------------------------------------------ janela

    nint WndProcImpl(nint h, uint m, nint w, nint l)
    {
        switch (m)
        {
            case 0x0312: // WM_HOTKEY
            case WM_APP + 1:
                if (IsWindowVisible(h) != 0) Esconder(); else Abrir();
                return 0;
            case WM_TIMER:
                if (w == TimerCursor) { _cursorVisivel = !_cursorVisivel; InvalidateRect(h, 0, 0); }
                else if (w == TimerIndice) { KillTimer(h, TimerIndice); MontarIndice(); }
                return 0;
            case 0x0006: // WM_ACTIVATE
                if ((w & 0xFFFF) == 0 && IsWindowVisible(h) != 0) Esconder(); // clicou fora
                return 0;
            case 0x0102: // WM_CHAR
                Digitar((char)w);
                return 0;
            case WM_KEYDOWN:
                Tecla((uint)w);
                return 0;
            case 0x0200: // WM_MOUSEMOVE
            {
                int i = LinhaEm((short)((l >> 16) & 0xFFFF));
                if (i >= 0 && i != _sel) { _sel = i; InvalidateRect(h, 0, 0); }
                return 0;
            }
            case WM_LBUTTONDOWN:
            {
                int i = LinhaEm((short)((l >> 16) & 0xFFFF));
                if (i >= 0) { _sel = i; Abrir(_res[i]); }
                return 0;
            }
            case WM_ERASEBKGND: return 1;
            case WM_PAINT: Pintar(); ValidateRect(h, 0); return 0;
            case WM_CLOSE: DestroyWindow(h); return 0;
            case WM_DESTROY: PostQuitMessage(0); return 0;
        }
        return DefWindowProcW(h, m, w, l);
    }

    // Medidas (em pontos de 100%; multiplicadas por _esc)
    int Px(double v) => (int)Math.Round(v * _esc);
    int Largura => Px(680);
    int AlturaBusca => Px(64);
    int AlturaLinha => Px(48);
    int AlturaRodape => Px(30);
    int AlturaTotal => AlturaBusca + (_res.Count > 0 ? Px(6) + _res.Count * AlturaLinha + Px(6) : 0) + AlturaRodape;

    void Abrir()
    {
        _accent = LerCorDeDestaque();
        int border = (int)_accent;
        DwmSetWindowAttribute(_hwnd, 34 /*DWMWA_BORDER_COLOR*/, ref border, 4);
        if (_indice.Count == 0 || Environment.TickCount64 - _indiceEm > 10 * 60_000) MontarIndice();

        // Monitor onde está o mouse; a caixa fica no alto, um pouco acima do meio.
        GetCursorPos(out var p);
        var mi = new MONITORINFO { cbSize = (uint)sizeof(MONITORINFO) };
        GetMonitorInfoW(MonitorFromPoint(p, 2), ref mi);
        SetWindowPos(_hwnd, -1, mi.rcWork.Left + 100, mi.rcWork.Top + 100, 10, 10, SWP_NOACTIVATE); // vai para o monitor certo
        double esc = GetDpiForWindow(_hwnd) / 96.0;
        if (esc != _esc || _fTexto == 0) { _esc = esc; CriarFontes(); }
        _texto = _demo ?? "";
        _demo = null;
        Atualizar();
        int x = mi.rcWork.Left + (mi.rcWork.Width - Largura) / 2;
        int y = mi.rcWork.Top + (int)(mi.rcWork.Height * 0.22);
        SetWindowPos(_hwnd, -1, x, y, Largura, AlturaTotal, SWP_SHOWWINDOW);
        ShowWindow(_hwnd, 5 /*SW_SHOW*/);
        SetForegroundWindow(_hwnd);
        SetFocus(_hwnd);
        _cursorVisivel = true;
        SetTimer(_hwnd, TimerCursor, 530, 0);
    }

    void Esconder()
    {
        KillTimer(_hwnd, TimerCursor);
        ShowWindow(_hwnd, SW_HIDE);
        LimparIcones();
        _res = [];
        TrimMemory();
    }

    void Redimensionar()
    {
        GetWindowRect(_hwnd, out var r);
        SetWindowPos(_hwnd, 0, r.Left, r.Top, Largura, AlturaTotal, 0x0004 /*SWP_NOZORDER*/ | SWP_NOACTIVATE);
        InvalidateRect(_hwnd, 0, 0);
    }

    int LinhaEm(int y)
    {
        int topo = AlturaBusca + Px(6);
        if (y < topo) return -1;
        int i = (y - topo) / AlturaLinha;
        return i < _res.Count ? i : -1;
    }

    // ------------------------------------------------------------------ teclado

    void Digitar(char c)
    {
        if (c == '\b') { if (_texto.Length > 0) _texto = _texto[..^1]; }
        else if (c == (char)127) // Ctrl+Backspace: apaga a última palavra
        {
            var t = _texto.TrimEnd();
            int i = t.LastIndexOf(' ');
            _texto = i < 0 ? "" : t[..(i + 1)];
        }
        else if (c == '\r' || c == '\x1b' || c == '\t' || c < ' ') return;
        else if (_texto.Length < 200) _texto += c;
        _cursorVisivel = true;
        Atualizar();
    }

    void Tecla(uint vk)
    {
        bool ctrl = GetKeyState((int)VK_CONTROL) < 0;
        switch (vk)
        {
            case VK_ESCAPE: Esconder(); break;
            case VK_RETURN: if (_res.Count > 0) Abrir(_res[Math.Clamp(_sel, 0, _res.Count - 1)]); break;
            case VK_DOWN: case VK_TAB: if (_res.Count > 0) { _sel = (_sel + 1) % _res.Count; InvalidateRect(_hwnd, 0, 0); } break;
            case VK_UP: if (_res.Count > 0) { _sel = (_sel - 1 + _res.Count) % _res.Count; InvalidateRect(_hwnd, 0, 0); } break;
            case 'V' when ctrl:
                var colado = LerAreaDeTransferencia();
                if (colado != null)
                {
                    _texto = (_texto + colado.ReplaceLineEndings(" ")).Trim();
                    if (_texto.Length > 200) _texto = _texto[..200];
                    Atualizar();
                }
                break;
        }
    }

    void Atualizar()
    {
        _res = Procurar(_texto);
        _sel = 0;
        Redimensionar();
    }

    // ------------------------------------------------------------------ abrir o escolhido

    void Abrir(Resultado r)
    {
        var it = r.Item;
        if (it.Tipo.StartsWith("Conta"))
        {
            CopiarParaAreaDeTransferencia(it.Alvo);
            Esconder();
            return;
        }
        Esconder();
        _uso[it.Alvo] = _uso.GetValueOrDefault(it.Alvo) + 1;
        SalvarUso();
        ShellExecuteW(0, "open", it.Alvo, null, null, 1 /*SW_SHOWNORMAL*/);
    }

    // ------------------------------------------------------------------ o que dá para achar

    static readonly (string Nome, string Alvo, string Chaves, char Glifo)[] Configuracoes =
    [
        ("Configurações", "ms-settings:", "ajustes opcoes painel", ''),
        ("Wi-Fi", "ms-settings:network-wifi", "internet rede wifi conexao", ''),
        ("Rede e internet", "ms-settings:network", "internet conexao ethernet cabo", ''),
        ("Bluetooth e dispositivos", "ms-settings:bluetooth", "fone controle mouse teclado parear", ''),
        ("Som", "ms-settings:sound", "volume audio alto-falante microfone fone", ''),
        ("Tela", "ms-settings:display", "resolucao monitor brilho escala zoom hz", ''),
        ("Papel de parede", "ms-settings:personalization-background", "fundo imagem tela de fundo", ''),
        ("Cores do Windows", "ms-settings:colors", "cor destaque modo escuro claro", ''),
        ("Temas", "ms-settings:themes", "aparencia tema", ''),
        ("Barra de tarefas", "ms-settings:taskbar", "barra icones", ''),
        ("Menu Iniciar", "ms-settings:personalization-start", "iniciar start", ''),
        ("Mouse", "ms-settings:mousetouchpad", "ponteiro cursor rolagem touchpad", ''),
        ("Teclado e idioma", "ms-settings:regionlanguage", "idioma lingua teclado regiao", ''),
        ("Data e hora", "ms-settings:dateandtime", "relogio fuso horario", ''),
        ("Energia e bateria", "ms-settings:powersleep", "bateria energia suspender desligar tela", ''),
        ("Armazenamento", "ms-settings:storagesense", "espaco disco limpeza memoria hd ssd", ''),
        ("Aplicativos instalados", "ms-settings:appsfeatures", "programas desinstalar remover apps", ''),
        ("Aplicativos padrão", "ms-settings:defaultapps", "abrir com navegador padrao", ''),
        ("Inicialização de aplicativos", "ms-settings:startupapps", "iniciar com o windows inicializacao", ''),
        ("Notificações", "ms-settings:notifications", "avisos alertas", ''),
        ("Windows Update", "ms-settings:windowsupdate", "atualizacao atualizar update", ''),
        ("Segurança do Windows", "windowsdefender:", "antivirus defender seguranca protecao", ''),
        ("Privacidade", "ms-settings:privacy", "permissoes camera localizacao", ''),
        ("Contas", "ms-settings:yourinfo", "usuario conta senha login", ''),
        ("Impressoras", "ms-settings:printers", "imprimir impressora scanner", ''),
        ("Modo de jogo", "ms-settings:gaming-gamemode", "jogos game xbox", ''),
        ("Gráficos", "ms-settings:display-advancedgraphics", "placa de video gpu desempenho", ''),
        ("Sobre este PC", "ms-settings:about", "especificacoes processador ram nome do pc", ''),
        ("Lixeira", "shell:RecycleBinFolder", "apagados excluidos lixo", ''),
        ("Este Computador", "shell:MyComputerFolder", "discos unidades meu computador", ''),
        ("Painel de Controle", "control", "painel controle classico", ''),
    ];

    void MontarIndice()
    {
        var lista = new List<Item>();
        var vistos = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        // Todos os aplicativos (os mesmos da lista "Todos" do Iniciar, inclusive os da Loja).
        foreach (var (nome, id) in AppsDoIniciar())
            if (vistos.Add(nome) && !nome.StartsWith("Desinstalar", StringComparison.OrdinalIgnoreCase)
                && !nome.StartsWith("Uninstall", StringComparison.OrdinalIgnoreCase))
                lista.Add(new Item(nome, "Aplicativo", @"shell:AppsFolder\" + id, @"shell:AppsFolder\" + id, Dobrar(nome), 60));

        foreach (var (nome, alvo, chaves, glifo) in Configuracoes)
            lista.Add(new Item(nome, "Configuração", alvo, null, Dobrar(nome + " " + chaves), 20, glifo));

        // Pastas principais e o que está logo dentro delas.
        var pastas = new (string Nome, Environment.SpecialFolder Pasta)[]
        {
            ("Área de Trabalho", Environment.SpecialFolder.DesktopDirectory), ("Documentos", Environment.SpecialFolder.MyDocuments),
            ("Imagens", Environment.SpecialFolder.MyPictures), ("Músicas", Environment.SpecialFolder.MyMusic),
            ("Vídeos", Environment.SpecialFolder.MyVideos), ("Pasta do usuário", Environment.SpecialFolder.UserProfile),
        };
        var downloads = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
        foreach (var (nome, pasta) in pastas.Select(p => (p.Nome, Environment.GetFolderPath(p.Pasta))).Append(("Downloads", downloads)))
        {
            if (!Directory.Exists(pasta)) continue;
            lista.Add(new Item(nome, "Pasta", pasta, pasta, Dobrar(nome + " " + Path.GetFileName(pasta)), 30));
            if (nome == "Pasta do usuário") continue;
            try
            {
                int n = 0;
                foreach (var e in Directory.EnumerateFileSystemEntries(pasta))
                {
                    if (++n > 400) break;
                    var info = new FileInfo(e);
                    if ((info.Attributes & (FileAttributes.Hidden | FileAttributes.System)) != 0) continue;
                    var titulo = info.Extension.Equals(".lnk", StringComparison.OrdinalIgnoreCase) || info.Extension.Equals(".url", StringComparison.OrdinalIgnoreCase)
                        ? Path.GetFileNameWithoutExtension(e) : Path.GetFileName(e);
                    if (titulo.Length == 0 || titulo.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase)) continue;
                    bool ehPasta = (info.Attributes & FileAttributes.Directory) != 0;
                    lista.Add(new Item(titulo, (ehPasta ? "Pasta em " : "Arquivo em ") + nome, e, e, Dobrar(titulo), 0));
                }
            }
            catch (Exception) { } // pasta sem permissão: só pula
        }
        _indice = lista;
        _indiceEm = Environment.TickCount64;
    }

    List<Resultado> Procurar(string texto)
    {
        var res = new List<Resultado>();
        var q = Dobrar(texto.Trim());
        if (q.Length == 0) return res;

        if (Conta(texto) is { } valor)
        {
            var mostra = Formatar(valor);
            res.Add(new Resultado(new Item("= " + mostra, "Conta · Enter copia o resultado", mostra, null, "", 0, ''), int.MaxValue));
        }

        foreach (var it in _indice)
        {
            int p = Pontuar(Dobrar(it.Titulo), it.Chaves, q);
            if (p <= 0) continue;
            p += it.Peso + Math.Min(_uso.GetValueOrDefault(it.Alvo), 20) * 25;
            res.Add(new Resultado(it, p));
        }
        return res.OrderByDescending(r => r.Pontos).ThenBy(r => r.Item.Titulo.Length).Take(MaxResultados).ToList();
    }

    static int Pontuar(string titulo, string chaves, string q)
    {
        if (titulo == q) return 1000;
        if (titulo.StartsWith(q)) return 800 - Math.Min(titulo.Length - q.Length, 100);
        int i = titulo.IndexOf(q, StringComparison.Ordinal);
        if (i > 0 && !char.IsLetterOrDigit(titulo[i - 1])) return 650; // começo de uma palavra
        if (i > 0) return 450;
        // Iniciais: "vsc" acha "Visual Studio Code"
        var iniciais = new string(titulo.Split(' ', '-', '.', '_').Where(p => p.Length > 0).Select(p => p[0]).ToArray());
        if (q.Length >= 2 && iniciais.StartsWith(q)) return 500;
        if (q.Length >= 3 && chaves.Contains(q, StringComparison.Ordinal)) return 350; // palavra-chave (ex.: "volume" → Som)
        // Letras na ordem, com buracos ("ntpd" → "notepad")
        if (q.Length >= 3 && titulo.Length > 0 && titulo[0] == q[0])
        {
            int j = 0;
            foreach (var c in titulo) if (j < q.Length && c == q[j]) j++;
            if (j == q.Length) return 120;
        }
        return 0;
    }

    /// <summary>Minúsculas e sem acentos, para "configuracoes" achar "Configurações".</summary>
    static string Dobrar(string s)
    {
        var sb = new StringBuilder(s.Length);
        foreach (var ch in s.ToLowerInvariant())
            sb.Append(ch switch
            {
                'á' or 'à' or 'â' or 'ã' or 'ä' => 'a', 'é' or 'è' or 'ê' or 'ë' => 'e', 'í' or 'ì' or 'î' or 'ï' => 'i',
                'ó' or 'ò' or 'ô' or 'õ' or 'ö' => 'o', 'ú' or 'ù' or 'û' or 'ü' => 'u', 'ç' => 'c', 'ñ' => 'n', _ => ch,
            });
        return sb.ToString();
    }

    // ------------------------------------------------------------------ contas

    /// <summary>Faz a conta se o texto for uma (ex.: "12*3+4", "2^10", "1,5 x 4", "20% de 150"). Senão, null.</summary>
    static double? Conta(string texto)
    {
        var t = texto.Replace(" ", "").Replace('×', '*').Replace('x', '*').Replace('X', '*').Replace('÷', '/').Replace(',', '.');
        var de = t.IndexOf("%de", StringComparison.OrdinalIgnoreCase);
        if (de > 0) t = "(" + t[..de] + "/100)*(" + t[(de + 3)..] + ")";
        if (t.Length < 3 || !t.Any(char.IsDigit) || !t.Any(c => "+-*/^%".Contains(c))) return null;
        if (t.Any(c => !"0123456789.+-*/^%()".Contains(c))) return null;
        int pos = 0;
        try
        {
            double v = Soma(t, ref pos);
            return pos == t.Length && double.IsFinite(v) ? v : null;
        }
        catch (Exception) { return null; }
    }

    static double Soma(string t, ref int p)
    {
        double v = Produto(t, ref p);
        while (p < t.Length && (t[p] == '+' || t[p] == '-'))
        {
            char op = t[p++];
            double r = Produto(t, ref p);
            v = op == '+' ? v + r : v - r;
        }
        return v;
    }

    static double Produto(string t, ref int p)
    {
        double v = Potencia(t, ref p);
        while (p < t.Length && (t[p] == '*' || t[p] == '/' || t[p] == '%'))
        {
            char op = t[p++];
            double r = Potencia(t, ref p);
            v = op == '*' ? v * r : op == '/' ? v / r : v % r;
        }
        return v;
    }

    static double Potencia(string t, ref int p)
    {
        double b = Unario(t, ref p);
        if (p < t.Length && t[p] == '^') { p++; return Math.Pow(b, Potencia(t, ref p)); }
        return b;
    }

    static double Unario(string t, ref int p)
    {
        if (p < t.Length && t[p] == '-') { p++; return -Unario(t, ref p); }
        if (p < t.Length && t[p] == '+') { p++; return Unario(t, ref p); }
        if (p < t.Length && t[p] == '(')
        {
            p++;
            double v = Soma(t, ref p);
            if (p >= t.Length || t[p] != ')') throw new FormatException();
            p++;
            return v;
        }
        int ini = p;
        while (p < t.Length && (char.IsDigit(t[p]) || t[p] == '.')) p++;
        if (ini == p) throw new FormatException();
        return double.Parse(t[ini..p], System.Globalization.CultureInfo.InvariantCulture);
    }

    /// <summary>Número no jeito brasileiro: 1.234,5</summary>
    static string Formatar(double v)
    {
        var s = Math.Round(v, 10).ToString("#,0.##########", System.Globalization.CultureInfo.InvariantCulture);
        return s.Replace(',', '\u0001').Replace('.', ',').Replace('\u0001', '.');
    }

    // ------------------------------------------------------------------ desenho

    void CriarFontes()
    {
        foreach (var f in new[] { _fTexto, _fTitulo, _fTipo, _fGlifo, _fGlifoPeq }) if (f != 0) DeleteObject(f);
        nint Fonte(double tam, int peso, string nome) =>
            CreateFontW(-Px(tam), 0, 0, 0, peso, 0, 0, 0, 1, 0, 0, 5 /*CLEARTYPE*/, 0, nome);
        _fTexto = Fonte(21, 400, "Segoe UI");
        _fTitulo = Fonte(15, 400, "Segoe UI");
        _fTipo = Fonte(12, 400, "Segoe UI");
        _fGlifo = Fonte(20, 400, "Segoe Fluent Icons");
        _fGlifoPeq = Fonte(18, 400, "Segoe Fluent Icons");
    }

    static uint Mistura(uint a, uint b, double t) =>
        Rgb((int)((a & 0xFF) * (1 - t) + (b & 0xFF) * t), (int)(((a >> 8) & 0xFF) * (1 - t) + ((b >> 8) & 0xFF) * t),
            (int)(((a >> 16) & 0xFF) * (1 - t) + ((b >> 16) & 0xFF) * t));

    void Pintar()
    {
        GetClientRect(_hwnd, out var cr);
        int W = cr.Width, H = cr.Height;
        if (W <= 0 || H <= 0) return;
        var tela = GetDC(_hwnd);
        var dc = CreateCompatibleDC(tela);
        var bmp = CreateCompatibleBitmap(tela, W, H);
        var velho = SelectObject(dc, bmp);

        uint fundo = Mistura(Rgb(28, 29, 36), _accent, 0.06);
        uint texto = Rgb(240, 240, 245), apagado = Rgb(140, 142, 155);
        var bFundo = CreateSolidBrush(fundo);
        var r = new RECT(0, 0, W, H);
        FillRect(dc, ref r, bFundo);
        SetBkMode(dc, 1);

        // Lupa e texto
        SelectObject(dc, _fGlifo);
        SetTextColor(dc, _accent);
        var rl = new RECT(Px(20), 0, Px(56), AlturaBusca);
        DrawTextW(dc, "", 1, ref rl, 0x25 /*CENTER|VCENTER|SINGLELINE*/);
        SelectObject(dc, _fTexto);
        var rt = new RECT(Px(60), 0, W - Px(20), AlturaBusca);
        if (_texto.Length == 0)
        {
            SetTextColor(dc, apagado);
            DrawTextW(dc, "Buscar apps, configurações, pastas ou fazer contas", -1, ref rt, 0x24 | 0x8000 /*ELLIPSIS*/);
        }
        else
        {
            SetTextColor(dc, texto);
            DrawTextW(dc, _texto, -1, ref rt, 0x24 | 0x4000 /*PATH_ELLIPSIS*/);
        }
        if (_cursorVisivel)
        {
            var medida = new RECT(0, 0, 0, 0);
            DrawTextW(dc, _texto.Length == 0 ? "" : _texto, -1, ref medida, 0x420 /*CALCRECT|SINGLELINE*/);
            int cx = Math.Min(Px(60) + medida.Right + Px(1), W - Px(22));
            var rc = new RECT(cx, Px(20), cx + Math.Max(1, Px(1.5)), AlturaBusca - Px(20));
            var bCursor = CreateSolidBrush(_accent);
            FillRect(dc, ref rc, bCursor);
            DeleteObject(bCursor);
        }

        if (_res.Count > 0)
        {
            var bLinha = CreateSolidBrush(Rgb(52, 54, 64));
            var rs = new RECT(Px(16), AlturaBusca, W - Px(16), AlturaBusca + Math.Max(1, Px(1)));
            FillRect(dc, ref rs, bLinha);
            DeleteObject(bLinha);

            int y = AlturaBusca + Px(6);
            for (int i = 0; i < _res.Count; i++, y += AlturaLinha)
            {
                var it = _res[i].Item;
                if (i == _sel)
                {
                    var bSel = CreateSolidBrush(Mistura(fundo, _accent, 0.32));
                    var pen = CreatePen(0, 1, Mistura(fundo, _accent, 0.32));
                    var ob = SelectObject(dc, bSel); var op = SelectObject(dc, pen);
                    RoundRect(dc, Px(8), y + Px(2), W - Px(8), y + AlturaLinha - Px(2), Px(10), Px(10));
                    SelectObject(dc, ob); SelectObject(dc, op);
                    DeleteObject(bSel); DeleteObject(pen);
                }
                int ic = Px(28), ix = Px(22), iy = y + (AlturaLinha - ic) / 2;
                if (it.IconeDe != null && Icone(it.IconeDe, ic) is var hb && hb != 0) DesenharBitmap(dc, hb, ix, iy, ic);
                else
                {
                    SelectObject(dc, _fGlifoPeq);
                    SetTextColor(dc, i == _sel ? texto : _accent);
                    var rg = new RECT(ix, y, ix + ic, y + AlturaLinha);
                    DrawTextW(dc, it.Glifo == '\0' ? "" : it.Glifo.ToString(), 1, ref rg, 0x25);
                }
                // Tipo à direita, nome à esquerda
                SelectObject(dc, _fTipo);
                SetTextColor(dc, i == _sel ? Rgb(225, 225, 235) : apagado);
                var rtipo = new RECT(W - Px(250), y, W - Px(22), y + AlturaLinha);
                DrawTextW(dc, it.Tipo, -1, ref rtipo, 0x26 /*RIGHT|VCENTER|SINGLELINE*/ | 0x8000);
                SelectObject(dc, _fTitulo);
                SetTextColor(dc, texto);
                var rn = new RECT(Px(64), y, W - Px(260), y + AlturaLinha);
                DrawTextW(dc, it.Titulo, -1, ref rn, 0x24 | 0x8000);
            }
        }

        // Rodapé com as teclas
        SelectObject(dc, _fTipo);
        SetTextColor(dc, Rgb(110, 112, 125));
        var rr = new RECT(Px(22), H - AlturaRodape, W - Px(22), H - Px(4));
        DrawTextW(dc, _texto.Length == 0 ? "Alt+Espaço abre e fecha  ·  Esc fecha" : "↑ ↓ escolher  ·  Enter abrir  ·  Esc fechar", -1, ref rr, 0x24);

        BitBlt(tela, 0, 0, W, H, dc, 0, 0, 0x00CC0020);
        SelectObject(dc, velho);
        DeleteObject(bmp);
        DeleteDC(dc);
        DeleteObject(bFundo);
        ReleaseDC(_hwnd, tela);
    }

    static void DesenharBitmap(nint dc, nint hb, int x, int y, int tam)
    {
        var mem = CreateCompatibleDC(dc);
        var velho = SelectObject(mem, hb);
        var bf = new BLENDFUNCTION { BlendOp = 0, SourceConstantAlpha = 255, AlphaFormat = 1 /*AC_SRC_ALPHA*/ };
        AlphaBlend(dc, x, y, tam, tam, mem, 0, 0, tam, tam, bf);
        SelectObject(mem, velho);
        DeleteDC(mem);
    }

    // ------------------------------------------------------------------ ícones e apps (Shell do Windows)

    static readonly Guid IID_IShellItem = new("43826d1e-e718-42ee-bc55-a1e261c37bfe");
    static readonly Guid IID_IShellItemImageFactory = new("bcc18b79-ba16-442f-80c4-8a59c30c463b");
    static readonly Guid IID_IEnumShellItems = new("70629033-e363-4a28-a567-0db78006e6d7");
    static readonly Guid BHID_EnumItems = new("94f60519-2850-4924-aa5a-d15e84868039");

    static void* VT(nint obj, int i) => (*(void***)obj)[i];
    static void Soltar(nint obj) { if (obj != 0) ((delegate* unmanaged[Stdcall]<nint, uint>)VT(obj, 2))(obj); }

    static string? Nome(nint item, uint sigdn)
    {
        nint s = 0;
        if (((delegate* unmanaged[Stdcall]<nint, uint, nint*, int>)VT(item, 5))(item, sigdn, &s) < 0 || s == 0) return null;
        try { return Marshal.PtrToStringUni(s); } finally { Marshal.FreeCoTaskMem(s); }
    }

    /// <summary>Nome e identificador de cada app da pasta "Aplicativos" do Windows (shell:AppsFolder).</summary>
    static List<(string Nome, string Id)> AppsDoIniciar()
    {
        var lista = new List<(string, string)>();
        nint pasta = 0, enumerador = 0;
        var iid = IID_IShellItem;
        if (SHCreateItemFromParsingName("shell:AppsFolder", 0, &iid, &pasta) < 0) return lista;
        try
        {
            var bhid = BHID_EnumItems; var iidE = IID_IEnumShellItems;
            if (((delegate* unmanaged[Stdcall]<nint, nint, Guid*, Guid*, nint*, int>)VT(pasta, 3))(pasta, 0, &bhid, &iidE, &enumerador) < 0)
                return lista;
            while (true)
            {
                nint item = 0; uint pegou = 0;
                if (((delegate* unmanaged[Stdcall]<nint, uint, nint*, uint*, int>)VT(enumerador, 3))(enumerador, 1, &item, &pegou) != 0 || pegou == 0) break;
                try
                {
                    var nome = Nome(item, 0 /*SIGDN_NORMALDISPLAY*/);
                    var id = Nome(item, 0x80018001 /*SIGDN_PARENTRELATIVEPARSING*/);
                    if (!string.IsNullOrWhiteSpace(nome) && !string.IsNullOrEmpty(id) && !id.StartsWith("http", StringComparison.OrdinalIgnoreCase))
                        lista.Add((nome, id));
                }
                finally { Soltar(item); }
            }
        }
        finally { Soltar(enumerador); Soltar(pasta); }
        return lista;
    }

    nint Icone(string de, int tam)
    {
        var chave = de + "|" + tam;
        if (_icones.TryGetValue(chave, out var hb)) return hb;
        hb = 0;
        nint fab = 0;
        var iid = IID_IShellItemImageFactory;
        if (SHCreateItemFromParsingName(de, 0, &iid, &fab) >= 0)
        {
            ((delegate* unmanaged[Stdcall]<nint, SIZE, uint, nint*, int>)VT(fab, 3))(fab, new SIZE { cx = tam, cy = tam }, 0x4 /*ICONONLY*/, &hb);
            Soltar(fab);
        }
        _icones[chave] = hb;
        return hb;
    }

    void LimparIcones()
    {
        foreach (var hb in _icones.Values) if (hb != 0) DeleteObject(hb);
        _icones.Clear();
    }

    // ------------------------------------------------------------------ mais usados (só neste PC)

    static string ArquivoUso => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Aurora", "busca-mais-usados.txt");

    void CarregarUso()
    {
        try
        {
            if (!File.Exists(ArquivoUso)) return;
            foreach (var linha in File.ReadLines(ArquivoUso).Take(300))
            {
                var i = linha.IndexOf('\t');
                if (i > 0 && int.TryParse(linha[..i], out var n)) _uso[linha[(i + 1)..]] = n;
            }
        }
        catch (Exception) { }
    }

    void SalvarUso()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(ArquivoUso)!);
            File.WriteAllLines(ArquivoUso, _uso.OrderByDescending(kv => kv.Value).Take(200).Select(kv => $"{kv.Value}\t{kv.Key}"));
        }
        catch (Exception) { }
    }

    // ------------------------------------------------------------------ área de transferência

    string? LerAreaDeTransferencia()
    {
        if (OpenClipboard(_hwnd) == 0) return null;
        try
        {
            var h = GetClipboardData(13 /*CF_UNICODETEXT*/);
            if (h == 0) return null;
            var p = GlobalLock(h);
            try { return p == 0 ? null : Marshal.PtrToStringUni(p); }
            finally { GlobalUnlock(h); }
        }
        finally { CloseClipboard(); }
    }

    void CopiarParaAreaDeTransferencia(string s)
    {
        if (OpenClipboard(_hwnd) == 0) return;
        try
        {
            EmptyClipboard();
            var bytes = (s.Length + 1) * 2;
            var h = GlobalAlloc(0x0002 /*GMEM_MOVEABLE*/, bytes);
            var p = GlobalLock(h);
            fixed (char* src = s) Buffer.MemoryCopy(src, (void*)p, bytes, s.Length * 2);
            ((char*)p)[s.Length] = '\0';
            GlobalUnlock(h);
            SetClipboardData(13, h);
        }
        finally { CloseClipboard(); }
    }

    static uint LerCorDeDestaque()
    {
        if (Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\DWM", "AccentColor", null) is int abgr)
            return (uint)abgr & 0xFFFFFF;
        return Rgb(96, 205, 255);
    }

    // ------------------------------------------------------------------ funções do Windows usadas só aqui

    const string U = "user32.dll";
    [DllImport(U)] static extern int RegisterHotKey(nint h, int id, uint mods, uint vk);
    [DllImport(U)] static extern int UnregisterHotKey(nint h, int id);
    [DllImport(U)] static extern nint SetFocus(nint h);
    [DllImport(U)] static extern short GetKeyState(int vk);
    [DllImport(U)] static extern uint GetDpiForWindow(nint h);
    [DllImport(U)] static extern int GetClientRect(nint h, out RECT r);
    [DllImport(U)] static extern int OpenClipboard(nint h);
    [DllImport(U)] static extern int CloseClipboard();
    [DllImport(U)] static extern int EmptyClipboard();
    [DllImport(U)] static extern nint GetClipboardData(uint fmt);
    [DllImport(U)] static extern nint SetClipboardData(uint fmt, nint h);
    [DllImport("kernel32.dll")] static extern nint GlobalAlloc(uint flags, nint bytes);
    [DllImport("kernel32.dll")] static extern nint GlobalLock(nint h);
    [DllImport("kernel32.dll")] static extern int GlobalUnlock(nint h);
    [DllImport("msimg32.dll")] static extern int AlphaBlend(nint dst, int x, int y, int w, int h, nint src, int sx, int sy, int sw, int sh, BLENDFUNCTION bf);
    [DllImport("ole32.dll")] static extern int CoInitializeEx(nint r, uint mode);
    [DllImport("ole32.dll")] static extern void CoUninitialize();
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHCreateItemFromParsingName(string path, nint bc, Guid* riid, nint* item);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern nint ShellExecuteW(nint h, string op, string file, string? args, string? dir, int show);
}
