using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.Json.Nodes;
using Microsoft.Win32;

namespace Aurora.Core;

/// <summary>Uma versão nova publicada no GitHub.</summary>
public sealed record Novidade(Version Versao, string ZipUrl, string Notas)
{
    public string Texto => Instalacao.Curta(Versao);
}

/// <summary>
/// Instalar, atualizar e desinstalar a Aurora. Fica na pasta de programas do usuário
/// (%LOCALAPPDATA%\Programs\Aurora), que não precisa de administrador, e aparece em
/// Configurações → Aplicativos. As versões novas vêm só da página de versões do próprio projeto no GitHub.
/// </summary>
public static class Instalacao
{
    public const string Repo = "RianAlvesTi/aurora";
    const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\Aurora";

    public static string Pasta => AppContext.BaseDirectory.TrimEnd('\\');
    public static string PastaPadrao { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "Aurora");
    static string PastaTemporaria => Path.Combine(Path.GetTempPath(), "Aurora-atualizar");
    static string AtalhoIniciar => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Aurora.lnk");
    static string AtalhoMesa => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Aurora.lnk");

    public static Version Versao { get; } = Assembly.GetExecutingAssembly().GetName().Version ?? new Version(0, 0, 0);
    public static string VersaoTexto => Curta(Versao);
    public static string Curta(Version v) => $"{v.Major}.{v.Minor}.{Math.Max(v.Build, 0)}";

    /// <summary>A cópia compilada na pasta do projeto: quem atualiza é o próprio projeto, não o GitHub.</summary>
    public static bool Desenvolvimento => (Pasta + "\\").Contains(@"\bin\Release\", StringComparison.OrdinalIgnoreCase)
                                          || (Pasta + "\\").Contains(@"\bin\Debug\", StringComparison.OrdinalIgnoreCase);
    public static bool Instalado => string.Equals(Pasta, PastaPadrao, StringComparison.OrdinalIgnoreCase);

    static HttpClient NovoHttp(TimeSpan espera)
    {
        var http = new HttpClient { Timeout = espera };
        http.DefaultRequestHeaders.UserAgent.ParseAdd($"Aurora/{VersaoTexto}");
        return http;
    }

    // ---------------------------------------------------------------- procurar e baixar versão nova

    /// <summary>Pergunta ao GitHub qual é a versão mais nova. Devolve null se esta já é a mais nova.</summary>
    public static async Task<Novidade?> ProcurarAsync()
    {
        using var http = NovoHttp(TimeSpan.FromSeconds(15));
        http.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        var json = JsonNode.Parse(await http.GetStringAsync($"https://api.github.com/repos/{Repo}/releases/latest"))!;
        var tag = json["tag_name"]?.GetValue<string>() ?? "";
        if (!Version.TryParse(tag.TrimStart('v', 'V'), out var versao)) return null;
        var zip = json["assets"]?.AsArray()
            .Select(a => (Nome: a?["name"]?.GetValue<string>(), Url: a?["browser_download_url"]?.GetValue<string>()))
            .FirstOrDefault(a => a.Nome == "Aurora.zip").Url;
        // Só aceita arquivo da página de versões deste projeto.
        if (zip == null || !zip.StartsWith($"https://github.com/{Repo}/releases/download/", StringComparison.Ordinal)) return null;
        var notas = json["body"]?.GetValue<string>() ?? "";
        return Normal(versao) > Normal(Versao) ? new Novidade(versao, zip, notas) : null;
    }

    static Version Normal(Version v) => new(v.Major, v.Minor, Math.Max(v.Build, 0));

    /// <summary>Baixa e abre o .zip numa pasta temporária. Devolve o Aurora.exe novo.</summary>
    public static async Task<string> BaixarAsync(Novidade n, IProgress<int> progresso)
    {
        var temp = PastaTemporaria;
        if (Directory.Exists(temp)) Directory.Delete(temp, true);
        Directory.CreateDirectory(temp);
        var zip = Path.Combine(temp, "Aurora.zip");
        using (var http = NovoHttp(TimeSpan.FromMinutes(15)))
        using (var resp = await http.GetAsync(n.ZipUrl, HttpCompletionOption.ResponseHeadersRead))
        {
            resp.EnsureSuccessStatusCode();
            var total = resp.Content.Headers.ContentLength ?? 0;
            await using var de = await resp.Content.ReadAsStreamAsync();
            await using var para = File.Create(zip);
            var buf = new byte[1 << 16];
            long feito = 0;
            int lido, ultimo = -1;
            while ((lido = await de.ReadAsync(buf)) > 0)
            {
                await para.WriteAsync(buf.AsMemory(0, lido));
                feito += lido;
                var pct = total > 0 ? (int)(feito * 100 / total) : 0;
                if (pct != ultimo) progresso.Report(ultimo = pct);
            }
        }
        var novo = Path.Combine(temp, "novo");
        await Task.Run(() => ZipFile.ExtractToDirectory(zip, novo));
        var exe = Path.Combine(novo, "Aurora", "Aurora.exe");
        if (!File.Exists(exe)) throw new InvalidDataException("O arquivo baixado não tem a Aurora dentro.");
        var v = FileVersionInfo.GetVersionInfo(Path.Combine(novo, "Aurora", "Aurora.dll"));
        if (new Version(v.FileMajorPart, v.FileMinorPart, v.FileBuildPart) != Normal(n.Versao))
            throw new InvalidDataException("O arquivo baixado não é da versão esperada.");
        return exe;
    }

    /// <summary>Abre a Aurora nova (da pasta temporária) para trocar os arquivos desta pasta. O painel deve fechar logo depois.</summary>
    public static void IniciarTroca(string exeNovo)
    {
        var psi = new ProcessStartInfo(exeNovo) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(exeNovo)! };
        psi.ArgumentList.Add("--atualizar");
        psi.ArgumentList.Add(Pasta);
        psi.ArgumentList.Add(Environment.ProcessId.ToString());
        Process.Start(psi)?.Dispose();
    }

    /// <summary>
    /// Roda na Aurora nova, de dentro da pasta temporária: espera o painel antigo fechar, fecha o ajudante,
    /// copia os arquivos novos por cima e abre a Aurora de novo. Devolve 0 se deu certo.
    /// </summary>
    public static int TrocarArquivos(string destino, int pidAntigo)
    {
        destino = Path.GetFullPath(destino).TrimEnd('\\');
        // Só troca uma pasta que é mesmo da Aurora, e nunca a cópia do projeto.
        if (!File.Exists(Path.Combine(destino, "Aurora.exe")) || (destino + "\\").Contains(@"\bin\", StringComparison.OrdinalIgnoreCase)) return 2;
        try { using var p = Process.GetProcessById(pidAntigo); p.WaitForExit(30_000); } catch (ArgumentException) { }
        FecharAjudante(destino);

        var origem = Pasta;
        foreach (var arquivo in Directory.EnumerateFiles(origem, "*", SearchOption.AllDirectories))
        {
            var alvo = Path.Combine(destino, Path.GetRelativePath(origem, arquivo));
            Directory.CreateDirectory(Path.GetDirectoryName(alvo)!);
            for (int tentativa = 0; ; tentativa++)
            {
                try { File.Copy(arquivo, alvo, true); break; }
                catch (IOException) when (tentativa < 20) { Thread.Sleep(500); }
                catch (UnauthorizedAccessException) when (tentativa < 20) { Thread.Sleep(500); }
            }
        }
        if (EhPastaPadrao(destino)) RegistrarDesinstalar(destino);
        AbrirAjudanteSePreciso(destino);
        Process.Start(new ProcessStartInfo(Path.Combine(destino, "Aurora.exe"), "--atualizado")
            { UseShellExecute = false, WorkingDirectory = destino })?.Dispose();
        return 0;
    }

    static bool EhPastaPadrao(string pasta) => string.Equals(pasta, PastaPadrao, StringComparison.OrdinalIgnoreCase);

    /// <summary>Apaga a pasta temporária da atualização (quando a Aurora já abriu da pasta certa).</summary>
    public static void LimparTemporarios()
    {
        if (Pasta.StartsWith(PastaTemporaria, StringComparison.OrdinalIgnoreCase)) return;
        Task.Run(async () =>
        {
            for (int i = 0; i < 6 && Directory.Exists(PastaTemporaria); i++)
            {
                try { Directory.Delete(PastaTemporaria, true); }
                catch (Exception) { await Task.Delay(5000); }
            }
        });
    }

    // ---------------------------------------------------------------- instalar e desinstalar

    /// <summary>
    /// Chamado pelo instalador depois de copiar os arquivos: cria os atalhos, aparece em Aplicativos
    /// e muda para cá o que apontava para uma pasta antiga da Aurora (o ajudante e o cursor).
    /// </summary>
    public static void Registrar()
    {
        CriarAtalho(AtalhoIniciar);
        CriarAtalho(AtalhoMesa);
        RegistrarDesinstalar(Pasta);

        // Ajudante ligado a partir de outra pasta (por exemplo, a do .zip): passa a abrir desta.
        if (Ajudante.AltTabOn || Ajudante.PapelOn || Ajudante.TemaOn || Ajudante.BuscaOn)
        {
            FecharAjudante(null);
            Ajudante.Set(); // grava o caminho novo para abrir com o Windows e abre o ajudante daqui
        }
        // Cursor da Aurora vindo de outra pasta: usa as cópias desta.
        var nome = Cursors.CurrentName();
        var atual = Reg.Get(Reg.CursorsKey, "Arrow") as string ?? "";
        if (atual.Contains(@"\Cursores\", StringComparison.OrdinalIgnoreCase) && !atual.StartsWith(Pasta, StringComparison.OrdinalIgnoreCase)
            && Cursors.List().FirstOrDefault(s => s.Folder != null && s.Folder.StartsWith(Cursors.AuroraFolder, StringComparison.OrdinalIgnoreCase)
                && s.Name.Equals(nome, StringComparison.OrdinalIgnoreCase)) is { } set)
            Cursors.Apply(set, Cursors.CurrentSize());
    }

    static void RegistrarDesinstalar(string pasta)
    {
        var exe = Path.Combine(pasta, "Aurora.exe");
        using var k = Registry.CurrentUser.CreateSubKey(UninstallKey);
        k.SetValue("DisplayName", "Aurora");
        k.SetValue("DisplayVersion", VersaoTexto);
        k.SetValue("Publisher", "Aurora");
        k.SetValue("DisplayIcon", exe);
        k.SetValue("InstallLocation", pasta);
        k.SetValue("UninstallString", $"\"{exe}\" --desinstalar");
        k.SetValue("URLInfoAbout", $"https://github.com/{Repo}");
        k.SetValue("NoModify", 1, RegistryValueKind.DWord);
        k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
        try
        {
            var kb = Directory.EnumerateFiles(pasta, "*", SearchOption.AllDirectories).Sum(f => new FileInfo(f).Length) / 1024;
            k.SetValue("EstimatedSize", (int)kb, RegistryValueKind.DWord);
        }
        catch (Exception) { }
    }

    static void CriarAtalho(string caminho)
    {
        var tipo = Type.GetTypeFromProgID("WScript.Shell");
        if (tipo == null) return;
        dynamic shell = Activator.CreateInstance(tipo)!;
        try
        {
            dynamic lnk = shell.CreateShortcut(caminho);
            lnk.TargetPath = Path.Combine(Pasta, "Aurora.exe");
            lnk.WorkingDirectory = Pasta;
            lnk.IconLocation = Path.Combine(Pasta, "Aurora.exe") + ",0";
            lnk.Description = "Aurora: Windows bonito e leve";
            lnk.Save();
            Marshal.FinalReleaseComObject(lnk);
        }
        finally { Marshal.FinalReleaseComObject(shell); }
    }

    /// <summary>O atalho aponta para esta Aurora? (para nunca apagar um atalho que é de outra coisa)</summary>
    static bool AtalhoNosso(string caminho)
    {
        if (!File.Exists(caminho)) return false;
        var tipo = Type.GetTypeFromProgID("WScript.Shell");
        if (tipo == null) return false;
        dynamic shell = Activator.CreateInstance(tipo)!;
        try
        {
            dynamic lnk = shell.CreateShortcut(caminho);
            string alvo = lnk.TargetPath;
            Marshal.FinalReleaseComObject(lnk);
            return string.Equals(alvo, Path.Combine(Pasta, "Aurora.exe"), StringComparison.OrdinalIgnoreCase);
        }
        finally { Marshal.FinalReleaseComObject(shell); }
    }

    /// <summary>
    /// "Desinstalar" de Configurações → Aplicativos: volta o Windows como era (Desfazer tudo), desliga o ajudante,
    /// tira os atalhos e o registro e apaga a pasta (só se for a pasta de programas). O Windhawk fica.
    /// </summary>
    public static void Desinstalar(Func<string, bool> perguntar, Action<string> avisar)
    {
        if (!perguntar("Desinstalar a Aurora?\n\nAntes de sair, ela volta o Windows exatamente como era antes da Aurora " +
                       "(cores, barra, Menu Iniciar, cursor, papel de parede, ícones, Alt+Tab e Área de Trabalho).")) return;

        var problemas = Snapshot.EnsureCaptured().Restore();
        Ajudante.RestoreOriginal();
        FecharAjudante(Pasta);
        if (Limpeza.PrecisaReiniciar && perguntar("Para a setinha dos atalhos e o menu do botão direito voltarem, o Explorador do Windows " +
                                                  "precisa reiniciar (a barra some e volta em uns segundos). Reiniciar agora?"))
            Limpeza.ReiniciarExplorador();

        foreach (var lnk in new[] { AtalhoIniciar, AtalhoMesa })
            try { if (AtalhoNosso(lnk)) File.Delete(lnk); } catch (Exception) { }
        Registry.CurrentUser.DeleteSubKeyTree(UninstallKey, false);
        if (problemas.Count == 0)
        {
            // O jeito original já voltou: as cópias guardadas e as preferências não servem mais.
            Registry.CurrentUser.DeleteSubKeyTree(Ajudante.ConfigKey, false);
            try { Directory.Delete(Snapshot.DataDir, true); } catch (Exception) { }
        }

        var fim = problemas.Count == 0 ? "A Aurora foi desinstalado e o Windows voltou a ser como era."
            : "A Aurora foi desinstalado. Só não deu para voltar: " + string.Join(", ", problemas) + ".";
        fim += "\n\nO Windhawk continua instalado. Se não quiser mais, desinstale ele também em Configurações → Aplicativos.";
        if (MeusVisuais.Listar().Count > 0) fim += "\n\nOs visuais que você salvou continuam guardados, para o caso de instalar de novo.";
        if (Instalado)
        {
            // A pasta só some depois que esta Aurora fechar.
            var psi = new ProcessStartInfo("cmd.exe") { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Path.GetTempPath() };
            psi.ArgumentList.Add("/c");
            psi.ArgumentList.Add($"ping -n 4 127.0.0.1 >nul & rmdir /s /q \"{Pasta}\"");
            Process.Start(psi)?.Dispose();
        }
        else fim += "\n\nPode apagar a pasta da Aurora quando quiser.";
        avisar(fim);
    }

    // ---------------------------------------------------------------- ajudante

    /// <summary>Fecha o ajudante (se a pasta for dada, só o que abriu dessa pasta).</summary>
    static void FecharAjudante(string? daPasta)
    {
        var meus = Process.GetProcessesByName("AuroraAjudante").Where(p =>
        {
            try { return daPasta == null || (p.MainModule?.FileName ?? "").StartsWith(daPasta + "\\", StringComparison.OrdinalIgnoreCase); }
            catch (Exception) { return false; }
        }).ToList();
        if (meus.Count == 0) return;
        foreach (var p in meus)
            EnumWindows((h, _) =>
            {
                GetWindowThreadProcessId(h, out var pid);
                if (pid == p.Id) PostMessageW(h, 0x0010, 0, 0); // WM_CLOSE
                return true;
            }, 0);
        foreach (var p in meus)
        {
            if (!p.WaitForExit(6000)) try { p.Kill(); p.WaitForExit(3000); } catch (Exception) { }
            p.Dispose();
        }
    }

    static void AbrirAjudanteSePreciso(string pasta)
    {
        if (!(Ajudante.AltTabOn || Ajudante.PapelOn || Ajudante.TemaOn || Ajudante.BuscaOn)) return;
        var exe = Path.Combine(pasta, "AuroraAjudante.exe");
        if (File.Exists(exe)) Process.Start(new ProcessStartInfo(exe) { UseShellExecute = false, WorkingDirectory = pasta })?.Dispose();
    }

    delegate bool EnumProc(nint h, nint l);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc cb, nint l);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(nint h, out int pid);
    [DllImport("user32.dll")] static extern bool PostMessageW(nint h, uint m, nint w, nint l);
}
