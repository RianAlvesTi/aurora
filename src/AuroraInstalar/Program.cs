using System.Diagnostics;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace AuroraInstalar;

/// <summary>
/// Instalar Aurora: pergunta, baixa o Aurora.zip mais novo do GitHub do projeto, copia para
/// %LOCALAPPDATA%\Programs\Aurora e abre a Aurora com "--instalado" (ela cria os atalhos e o
/// "Desinstalar" de Configurações → Aplicativos). Para testar sem mexer na instalação de verdade:
///   Instalar-Aurora.exe --zip C:\caminho\Aurora.zip --pasta C:\outra\pasta
/// (com --pasta a Aurora abre normal, sem criar atalhos nem registro).
/// </summary>
static unsafe class Program
{
    const string Repo = "RianAlvesTi/aurora";
    const string Titulo = "Instalar a Aurora";
    const uint WM_DESTROY = 0x0002, WM_CLOSE = 0x0010, WM_SETFONT = 0x0030, WM_APP = 0x8000;
    const uint MsgProgresso = WM_APP + 1, MsgFim = WM_APP + 2;
    const uint PBM_SETPOS = 0x0402, PBM_SETRANGE32 = 0x0406, PBM_SETMARQUEE = 0x040A;

    static nint _janela, _texto, _barra;
    static volatile string _etapa = "Preparando...";
    static int _codigo;
    static string _erro = "";
    static readonly WndProc _proc = Proc;

    [STAThread]
    static int Main(string[] args)
    {
        string? zipLocal = Valor(args, "--zip");
        string? pastaTeste = Valor(args, "--pasta");
        var destino = pastaTeste ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "Aurora");
        destino = Path.GetFullPath(destino).TrimEnd('\\');

        bool jaTem = File.Exists(Path.Combine(destino, "Aurora.exe"));
        var pergunta = jaTem
            ? "A Aurora já está instalada neste PC.\n\nInstalar a versão mais nova por cima? Tudo o que você escolheu continua igual."
            : "Instalar a Aurora?\n\nEle vai para a pasta de programas do seu usuário, ganha atalhos no Menu Iniciar e na Área de Trabalho " +
              "e aparece em Configurações → Aplicativos, para desinstalar quando quiser.\n\nNão precisa de administrador. O download tem cerca de 60 MB.";
        if (MessageBoxW(0, pergunta, Titulo, 0x4 /*YESNO*/ | 0x20 /*QUESTION*/) != 6 /*IDYES*/) return 1;

        // O painel da Aurora aberto desta pasta trava os arquivos.
        while (Abertos("Aurora", destino).Count > 0)
            if (MessageBoxW(0, "Feche a Aurora (a janela do painel) para continuar e clique em Repetir.", Titulo,
                    0x5 /*RETRYCANCEL*/ | 0x30 /*WARNING*/) != 4 /*IDRETRY*/) return 1;

        CriarJanela();
        var trabalho = new Thread(() =>
        {
            try { Instalar(zipLocal, destino); _codigo = 0; }
            catch (Exception ex) { _codigo = 2; _erro = ex.Message; }
            PostMessageW(_janela, MsgFim, 0, 0);
        }) { IsBackground = true };
        trabalho.Start();

        while (GetMessageW(out var m, 0, 0, 0) > 0)
        {
            TranslateMessage(ref m);
            DispatchMessageW(ref m);
        }

        if (_codigo != 0)
        {
            MessageBoxW(0, "Não deu para instalar a Aurora.\n\n" + _erro + "\n\nConfira a internet e tente de novo.", Titulo, 0x10 /*ERROR*/);
            return _codigo;
        }
        var exe = Path.Combine(destino, "Aurora.exe");
        var psi = new ProcessStartInfo(exe) { UseShellExecute = false, WorkingDirectory = destino };
        if (pastaTeste == null) psi.ArgumentList.Add("--instalado");
        Process.Start(psi)?.Dispose();
        return 0;
    }

    static string? Valor(string[] args, string nome)
    {
        int i = Array.IndexOf(args, nome);
        return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
    }

    // ---------------------------------------------------------------- o trabalho (em outra linha)

    static void Instalar(string? zipLocal, string destino)
    {
        var temp = Path.Combine(Path.GetTempPath(), "Aurora-instalar");
        if (Directory.Exists(temp)) Directory.Delete(temp, true);
        Directory.CreateDirectory(temp);
        try
        {
            string zip;
            if (zipLocal != null) zip = Path.GetFullPath(zipLocal);
            else
            {
                Etapa("Procurando a versão mais nova...", -1);
                using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(15) };
                http.DefaultRequestHeaders.UserAgent.ParseAdd("Aurora-Instalar/0.6");
                http.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
                var url = UrlDoZip(http.GetStringAsync($"https://api.github.com/repos/{Repo}/releases/latest").GetAwaiter().GetResult());
                zip = Path.Combine(temp, "Aurora.zip");
                Baixar(http, url, zip);
            }

            Etapa("Abrindo o pacote...", -1);
            var novo = Path.Combine(temp, "novo");
            ZipFile.ExtractToDirectory(zip, novo);
            var origem = Path.Combine(novo, "Aurora");
            if (!File.Exists(Path.Combine(origem, "Aurora.exe"))) throw new InvalidDataException("O arquivo baixado não tem a Aurora dentro.");

            Etapa("Instalando...", -1);
            FecharAjudante(destino);
            var arquivos = Directory.GetFiles(origem, "*", SearchOption.AllDirectories);
            for (int i = 0; i < arquivos.Length; i++)
            {
                var alvo = Path.Combine(destino, Path.GetRelativePath(origem, arquivos[i]));
                Directory.CreateDirectory(Path.GetDirectoryName(alvo)!);
                for (int tentativa = 0; ; tentativa++)
                {
                    try { File.Copy(arquivos[i], alvo, true); break; }
                    catch (IOException) when (tentativa < 20) { Thread.Sleep(500); }
                    catch (UnauthorizedAccessException) when (tentativa < 20) { Thread.Sleep(500); }
                }
                if (i % 10 == 0) Etapa("Instalando...", i * 100 / arquivos.Length);
            }
            Etapa("Pronto!", 100);
        }
        finally
        {
            try { Directory.Delete(temp, true); } catch (Exception) { }
        }
    }

    static string UrlDoZip(string json)
    {
        using var doc = JsonDocument.Parse(json);
        foreach (var a in doc.RootElement.GetProperty("assets").EnumerateArray())
            if (a.GetProperty("name").GetString() == "Aurora.zip" && a.GetProperty("browser_download_url").GetString() is { } url
                && url.StartsWith($"https://github.com/{Repo}/releases/download/", StringComparison.Ordinal))
                return url;
        throw new InvalidDataException("A página da Aurora não tem o arquivo para baixar.");
    }

    static void Baixar(HttpClient http, string url, string para)
    {
        using var resp = http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead).GetAwaiter().GetResult();
        resp.EnsureSuccessStatusCode();
        long total = resp.Content.Headers.ContentLength ?? 0, feito = 0;
        using var de = resp.Content.ReadAsStream();
        using var arq = File.Create(para);
        var buf = new byte[1 << 16];
        int lido, ultimo = -1;
        while ((lido = de.Read(buf)) > 0)
        {
            arq.Write(buf, 0, lido);
            feito += lido;
            int pct = total > 0 ? (int)(feito * 100 / total) : 0;
            if (pct != ultimo) Etapa($"Baixando a Aurora... {pct}%  ({feito / 1048576} de {total / 1048576} MB)", ultimo = pct);
        }
    }

    static void Etapa(string texto, int pct)
    {
        _etapa = texto;
        PostMessageW(_janela, MsgProgresso, pct, 0);
    }

    static List<Process> Abertos(string nome, string pasta) => Process.GetProcessesByName(nome).Where(p =>
    {
        try { return (p.MainModule?.FileName ?? "").StartsWith(pasta + "\\", StringComparison.OrdinalIgnoreCase); }
        catch (Exception) { return false; }
    }).ToList();

    /// <summary>O ajudante (Alt+Tab, busca) desta pasta trava os arquivos: pede para ele fechar. A Aurora abre ele de novo.</summary>
    static void FecharAjudante(string pasta)
    {
        var meus = Abertos("AuroraAjudante", pasta);
        foreach (var p in meus)
            EnumWindows((h, _) =>
            {
                GetWindowThreadProcessId(h, out var pid);
                if (pid == p.Id) PostMessageW(h, WM_CLOSE, 0, 0);
                return true;
            }, 0);
        foreach (var p in meus)
        {
            if (!p.WaitForExit(6000)) try { p.Kill(); p.WaitForExit(3000); } catch (Exception) { }
            p.Dispose();
        }
    }

    // ---------------------------------------------------------------- a janelinha de progresso

    static void CriarJanela()
    {
        var icc = new INITCOMMONCONTROLSEX { dwSize = 8, dwICC = 0x20 /*ICC_PROGRESS_CLASS*/ };
        InitCommonControlsEx(ref icc);
        var inst = GetModuleHandleW(0);
        fixed (char* cls = "AuroraInstalar")
        {
            var wc = new WNDCLASSEX
            {
                cbSize = (uint)sizeof(WNDCLASSEX),
                lpfnWndProc = Marshal.GetFunctionPointerForDelegate(_proc),
                hInstance = inst,
                hCursor = LoadCursorW(0, 32512),
                hbrBackground = 16, // COLOR_BTNFACE + 1
                hIcon = LoadIconW(inst, 32512),
                lpszClassName = (nint)cls,
            };
            RegisterClassExW(ref wc);
        }
        float e = GetDpiForSystem() / 96f;
        int S(int v) => (int)(v * e);
        int w = S(440), h = S(150);
        int x = (GetSystemMetrics(0) - w) / 2, y = (GetSystemMetrics(1) - h) / 2;
        _janela = CreateWindowExW(0, "AuroraInstalar", Titulo, 0x00C80000 /*CAPTION|SYSMENU*/ | 0x10000000 /*VISIBLE*/, x, y, w, h, 0, 0, inst, 0);
        _texto = CreateWindowExW(0, "STATIC", "Preparando...", 0x50000000 /*CHILD|VISIBLE*/, S(20), S(20), S(390), S(24), _janela, 0, inst, 0);
        _barra = CreateWindowExW(0, "msctls_progress32", "", 0x50000000 | 0x08 /*PBS_MARQUEE*/, S(20), S(54), S(390), S(18), _janela, 0, inst, 0);
        var fonte = CreateFontW(-S(15), 0, 0, 0, 400, 0, 0, 0, 1, 0, 0, 5 /*CLEARTYPE*/, 0, "Segoe UI");
        SendMessageW(_texto, WM_SETFONT, fonte, 1);
        SendMessageW(_barra, PBM_SETRANGE32, 0, 100);
        SendMessageW(_barra, PBM_SETMARQUEE, 1, 30);
    }

    static bool _marquee = true;

    static nint Proc(nint h, uint m, nint w, nint l)
    {
        switch (m)
        {
            case MsgProgresso:
                SetWindowTextW(_texto, _etapa);
                int pct = (int)w;
                bool marquee = pct < 0;
                if (marquee != _marquee)
                {
                    var estilo = GetWindowLongW(_barra, -16);
                    SetWindowLongW(_barra, -16, marquee ? estilo | 0x08 : estilo & ~0x08);
                    SendMessageW(_barra, PBM_SETMARQUEE, marquee ? 1 : 0, 30);
                    _marquee = marquee;
                }
                if (!marquee) SendMessageW(_barra, PBM_SETPOS, pct, 0);
                return 0;
            case MsgFim:
                DestroyWindow(h);
                return 0;
            case WM_CLOSE:
                return 0; // não deixa fechar no meio da cópia
            case WM_DESTROY:
                PostQuitMessage(0);
                return 0;
        }
        return DefWindowProcW(h, m, w, l);
    }

    // ---------------------------------------------------------------- Windows

    delegate nint WndProc(nint h, uint m, nint w, nint l);
    delegate bool EnumProc(nint h, nint l);

    [StructLayout(LayoutKind.Sequential)]
    struct WNDCLASSEX
    {
        public uint cbSize, style;
        public nint lpfnWndProc;
        public int cbClsExtra, cbWndExtra;
        public nint hInstance, hIcon, hCursor, hbrBackground, lpszMenuName, lpszClassName, hIconSm;
    }

    [StructLayout(LayoutKind.Sequential)] struct MSG { public nint hwnd; public uint message; public nint wParam, lParam; public uint time; public int x, y; }
    [StructLayout(LayoutKind.Sequential)] struct INITCOMMONCONTROLSEX { public uint dwSize, dwICC; }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int MessageBoxW(nint h, string text, string caption, uint type);
    [DllImport("user32.dll")] static extern ushort RegisterClassExW(ref WNDCLASSEX wc);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern nint CreateWindowExW(uint ex, string cls, string name, uint style, int x, int y, int w, int h, nint parent, nint menu, nint inst, nint param);
    [DllImport("user32.dll")] static extern nint DefWindowProcW(nint h, uint m, nint w, nint l);
    [DllImport("user32.dll")] static extern int GetMessageW(out MSG m, nint h, uint min, uint max);
    [DllImport("user32.dll")] static extern bool TranslateMessage(ref MSG m);
    [DllImport("user32.dll")] static extern nint DispatchMessageW(ref MSG m);
    [DllImport("user32.dll")] static extern bool PostMessageW(nint h, uint m, nint w, nint l);
    [DllImport("user32.dll")] static extern nint SendMessageW(nint h, uint m, nint w, nint l);
    [DllImport("user32.dll")] static extern void PostQuitMessage(int code);
    [DllImport("user32.dll")] static extern bool DestroyWindow(nint h);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool SetWindowTextW(nint h, string text);
    [DllImport("user32.dll")] static extern int GetWindowLongW(nint h, int i);
    [DllImport("user32.dll")] static extern int SetWindowLongW(nint h, int i, int v);
    [DllImport("user32.dll")] static extern nint LoadCursorW(nint inst, nint id);
    [DllImport("user32.dll")] static extern nint LoadIconW(nint inst, nint id);
    [DllImport("user32.dll")] static extern int GetSystemMetrics(int i);
    [DllImport("user32.dll")] static extern uint GetDpiForSystem();
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc cb, nint l);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(nint h, out int pid);
    [DllImport("kernel32.dll")] static extern nint GetModuleHandleW(nint name);
    [DllImport("comctl32.dll")] static extern bool InitCommonControlsEx(ref INITCOMMONCONTROLSEX icc);
    [DllImport("gdi32.dll", CharSet = CharSet.Unicode)]
    static extern nint CreateFontW(int h, int w, int esc, int ori, int weight, uint italic, uint under, uint strike, uint charset,
        uint outPrec, uint clipPrec, uint quality, uint pitch, string face);
}
