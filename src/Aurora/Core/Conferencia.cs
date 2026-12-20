using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;

namespace Aurora.Core;

/// <summary>
/// Depois de aplicar, confere se o Windows aceitou mesmo cada mudança, em vez de dizer "Pronto!" no escuro.
/// Só lê: nada é mudado aqui. Na barra e no Iniciar confere também se a extensão do Windhawk está dentro do
/// programa que desenha cada um: a escolha pode estar guardada e, mesmo assim, nada mudar na tela.
/// </summary>
public static class Conferencia
{
    /// <summary>O que a pessoa pediu. null = não foi pedido, então não é conferido.</summary>
    public sealed record Pedido(VisualSettings Visual)
    {
        public CursorSet? Cursor { get; init; }
        public int TamanhoCursor { get; init; }
        public string? Barra { get; init; }
        public string? Iniciar { get; init; }
        public bool? SemSeta { get; init; }
        public bool? MenuCompleto { get; init; }
        public bool? IconesEscondidos { get; init; }
    }

    /// <summary>Uma mudança que não pegou. Mod = a extensão do Windhawk, quando é ela que falta.</summary>
    public sealed record Falha(string Nome, string Motivo, string? Mod = null)
    {
        public override string ToString() => $"{Nome} ({Motivo})";
    }

    /// <summary>Resultado da última conferência, para o "Copiar relatório".</summary>
    public static string Ultima { get; private set; } = "ainda não foi feita desde que a Aurora abriu";

    public static List<Falha> Conferir(Pedido p)
    {
        var f = new List<Falha>();
        const string naoGuardou = "o Windows não guardou a escolha";
        void Igual<T>(string nome, T pedido, T agora) { if (!Equals(pedido, agora)) f.Add(new(nome, naoGuardou)); }

        VisualSettings q = p.Visual, a = SystemSettings.Read();
        if (!TemaAuto.Enabled) // no automático quem manda no tema é o horário
        {
            Igual("tema", q.Dark, a.Dark);
            Igual("cor na barra", q.AccentOnTaskbar && q.Dark, a.AccentOnTaskbar);
        }
        Igual("cor de destaque", q.Accent, a.Accent);
        Igual("transparência", q.Transparency, a.Transparency);
        Igual("sombras nas janelas", q.Shadows, a.Shadows);
        Igual("posição dos ícones", q.IconsLeft, a.IconsLeft);
        Igual("botão Pesquisa", q.ShowSearch, a.ShowSearch);
        Igual("botão Visão de tarefas", q.ShowTaskView, a.ShowTaskView);
        Igual("botão Widgets", q.ShowWidgets, a.ShowWidgets);
        Igual("organização do Menu Iniciar", q.StartLayout, a.StartLayout);
        Igual("o que aparece no Menu Iniciar", (q.StartRecentApps, q.StartRecentFiles, q.StartTips), (a.StartRecentApps, a.StartRecentFiles, a.StartTips));
        if (q.WallpaperPath != null && !q.WallpaperPath.Equals(Native.GetWallpaper(), StringComparison.OrdinalIgnoreCase))
            f.Add(new("papel de parede", "continua a imagem de antes"));

        if (p.Cursor is { } c)
        {
            var seta = Environment.ExpandEnvironmentVariables(Reg.Get(Reg.CursorsKey, "Arrow") as string ?? "");
            if (!c.Name.Equals(Cursors.CurrentName(), StringComparison.OrdinalIgnoreCase)) f.Add(new("cursor", naoGuardou));
            else if (seta != "" && !File.Exists(seta)) f.Add(new("cursor", "o arquivo dele não existe mais"));
            else if (p.TamanhoCursor != Cursors.CurrentSize()) f.Add(new("tamanho do cursor", naoGuardou));
        }

        Extensao("visual da barra", Windhawk.TaskbarMod, p.Barra);
        Extensao("visual do Iniciar", Windhawk.StartMod, p.Iniciar);

        if (p.SemSeta is { } seta1) Igual("setinha dos atalhos", seta1, Limpeza.SemSeta);
        if (p.MenuCompleto is { } menu) Igual("menu do botão direito", menu, Limpeza.MenuCompleto);
        if (p.IconesEscondidos is { } icones) Igual("ícones da Área de Trabalho", icones, Limpeza.IconesEscondidos);

        if ((Ajudante.AltTabOn || Ajudante.PapelOn || Ajudante.TemaOn || Ajudante.BuscaOn) && Ajudante.Available && !Ajudante.Running)
            f.Add(new("ajudante da Aurora", "está fechado, e é ele que cuida do Alt+Tab, da busca e da aurora animada"));

        Ultima = f.Count == 0 ? "tudo certo" : string.Join("; ", f);
        return f;

        void Extensao(string nome, string mod, string? visual)
        {
            if (visual == null) return;
            string? motivo = null;
            if ((Windhawk.CurrentTheme(mod) ?? "") != visual) motivo = "a escolha não foi guardada";
            else if (visual == "") return; // visual normal: não depende do Windhawk
            else if (!WindhawkServico.Rodando) motivo = "o Windhawk está desligado";
            else if (!Windhawk.ModEnabled(mod)) motivo = "a extensão está desligada no Windhawk";
            else if (Carregada(mod) == false) motivo = "o Windhawk ainda não conseguiu entrar nela";
            if (motivo != null) f.Add(new(nome, mod == Windhawk.StartMod ? motivo.Replace("nela", "nele") : motivo, mod));
        }
    }

    /// <summary>Confere várias vezes por alguns segundos: a barra e o Iniciar demoram um pouco para carregar o visual.</summary>
    public static async Task<List<Falha>> ConferirComCalma(Pedido p, int segundos = 10)
    {
        await Task.Delay(500); // se outro programa desfaz a mudança, dá tempo de aparecer
        var relogio = Stopwatch.StartNew();
        while (true)
        {
            var f = await Task.Run(() => Conferir(p));
            // Só vale esperar mais pelo Windhawk; o resto muda na hora ou não muda.
            double limite = f.Any(x => x.Mod != null) && WindhawkServico.Rodando ? segundos : 2;
            if (f.Count == 0 || relogio.Elapsed.TotalSeconds > limite) return f;
            await Task.Delay(400);
        }
    }

    /// <summary>A extensão está mesmo dentro do programa que desenha a barra ou o Iniciar? null = não dá para saber.</summary>
    public static bool? Carregada(string mod)
    {
        try
        {
            if (mod == Windhawk.TaskbarMod)
            {
                var barra = FindWindowW("Shell_TrayWnd", null);
                if (barra == 0) return null;
                GetWindowThreadProcessId(barra, out var pid);
                using var p = Process.GetProcessById(pid);
                return Tem(p, mod);
            }
            // O Iniciar só abre quando precisa: se não está aberto, ele carrega o visual na próxima vez.
            var sessao = Process.GetCurrentProcess().SessionId;
            bool? achou = null;
            foreach (var p in Process.GetProcessesByName("StartMenuExperienceHost"))
                using (p)
                    if (p.SessionId == sessao) achou = achou == true || Tem(p, mod);
            return achou;
        }
        catch (Exception) { return null; } // o Windows não deixou olhar, ou o programa fechou bem agora
    }

    static bool Tem(Process p, string mod) =>
        p.Modules.Cast<ProcessModule>().Any(m => m.ModuleName.StartsWith(mod, StringComparison.OrdinalIgnoreCase));

    /// <summary>Fecha o Menu Iniciar; o Windows abre de novo sozinho, e aí o Windhawk entra nele.</summary>
    public static void ReabrirIniciar()
    {
        var sessao = Process.GetCurrentProcess().SessionId;
        foreach (var p in Process.GetProcessesByName("StartMenuExperienceHost"))
            using (p)
                try { if (p.SessionId == sessao) p.Kill(); } catch (Exception) { }
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern nint FindWindowW(string cls, string? name);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(nint h, out int pid);
}
