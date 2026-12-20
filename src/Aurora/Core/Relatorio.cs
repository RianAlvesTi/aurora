using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace Aurora.Core;

/// <summary>
/// "Copiar relatório": um resumo do estado da Aurora para mandar a quem está ajudando.
/// Não leva nada pessoal: sem nome de usuário (as pastas aparecem como %USERPROFILE%), sem fotos, sem arquivos.
/// </summary>
public static class Relatorio
{
    public static string Gerar()
    {
        var l = new List<string>();
        void Linha(string s) => l.Add(s);
        string Tenta(Func<string> f) { try { return f(); } catch (Exception ex) { return "(não deu para ler: " + ex.GetType().Name + ")"; } }

        Linha($"Relatório da Aurora · {DateTime.Now:dd/MM/yyyy HH:mm}");
        Linha($"Aurora {Instalacao.VersaoTexto} · " + (Instalacao.Instalado ? "instalada" : Instalacao.Desenvolvimento ? "cópia do projeto" : "pasta própria")
              + $" · {Anonimo(Instalacao.Pasta)}");
        Linha("Windows: " + Tenta(() =>
        {
            using var k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion");
            var build = k?.GetValue("CurrentBuild") as string ?? "?";
            var nome = int.TryParse(build, out var b) && b >= 22000 ? "Windows 11" : "Windows 10";
            return $"{nome} {k?.GetValue("DisplayVersion")} (build {build}.{k?.GetValue("UBR")}) · {RuntimeInformation.OSArchitecture} · " +
                   $"{System.Globalization.CultureInfo.CurrentUICulture.Name} · escala {GetDpiForSystem() * 100 / 96}%";
        }));
        Linha("");

        Linha("Windhawk (barra e Menu Iniciar):");
        l.AddRange(Tenta(() =>
        {
            var r = new List<string>();
            var exe = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Windhawk", "windhawk.exe");
            if (!File.Exists(exe)) { r.Add("  não instalado"); return string.Join("\n", r); }
            r.Add($"  versão {FileVersionInfo.GetVersionInfo(exe).ProductVersion} · serviço {(WindhawkServico.Rodando ? "ligado" : "DESLIGADO")}"
                  + $" · arquivos de apoio {(WindhawkInstaller.SupportReady ? "ok" : "FALTANDO")}");
            var pasta = Path.Combine(WindhawkInstaller.AppDataPath(), "Engine", "Mods", "64");
            foreach (var (mod, nome) in new[] { (Windhawk.TaskbarMod, "Taskbar Styler"), (Windhawk.StartMod, "Start Menu Styler") })
            {
                using var k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Windhawk\Engine\Mods\" + mod);
                if (k == null) { r.Add($"  {nome}: não instalada"); continue; }
                var dll = k.GetValue("LibraryFileName") as string ?? "";
                r.Add($"  {nome}: versão {k.GetValue("Version")} · {(Windhawk.ModEnabled(mod) ? "ligada" : "DESLIGADA")}"
                      + $" · arquivo {(File.Exists(Path.Combine(pasta, dll)) ? "ok" : "FALTANDO")} · visual: " + (Windhawk.CurrentTheme(mod) is { Length: > 0 } t ? t : "normal"));
            }
            return string.Join("\n", r);
        }).Split('\n'));
        Linha("");

        Linha("Ajudante (Alt+Tab, busca, papel animado, tema automático):");
        Linha("  " + Tenta(() =>
        {
            var p = Process.GetProcessesByName("AuroraAjudante");
            var estado = p.Length == 0 ? "fechado" : $"ligado ({Math.Round(p[0].PrivateMemorySize64 / 1048576.0, 1)} MB)";
            foreach (var x in p) x.Dispose();
            return estado;
        }));
        Linha($"  Alt+Tab: {Liga(AltTab.Enabled)} ({AltTab.Style}, fundo {AltTab.Fundo}) · Busca Alt+Espaço: {Liga(BuscaRapida.Enabled).Replace("ado", "ada")}"
              + (BuscaRapida.Erro is { } erro ? $" (aviso: {erro})" : "")
              + $" · Papel animado: {Liga(PapelAnimado.Enabled)} · Tema automático: {Liga(TemaAuto.Enabled)}");
        Linha("  Abre com o Windows: " + Tenta(() =>
        {
            using var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run");
            return k?.GetValue("Aurora") is string run
                ? (File.Exists(run.Trim('"')) ? "sim" : "sim, mas o arquivo não existe mais: " + Anonimo(run))
                : "não";
        }));
        Linha("");

        Linha("Visual:");
        Linha("  " + Tenta(() =>
        {
            var s = SystemSettings.Read();
            return $"tema {(s.Dark ? "escuro" : "claro")} · transparência: {Sim(s.Transparency)} · ícones da barra {(s.IconsLeft ? "à esquerda" : "no centro")}";
        }));
        Linha("  Cursor: " + Tenta(() => $"{Cursors.CurrentName()} ({Cursors.CurrentSize()}) · " +
            (Reg.Get(Reg.CursorsKey, "Arrow") is string seta && seta.Length > 0 && !seta.Contains('%') && !File.Exists(seta)
                ? "o arquivo do cursor NÃO EXISTE mais" : "arquivos ok")));
        Linha("  Área de Trabalho: " + Tenta(() =>
            $"sem setinha: {Sim(Limpeza.SemSeta)} · menu completo: {Sim(Limpeza.MenuCompleto)} · ícones escondidos: {Sim(Limpeza.IconesEscondidos)}"));
        Linha("  Última conferência: " + Anonimo(Conferencia.Ultima));
        Linha("  Extensão na barra: " + Dentro(Windhawk.TaskbarMod) + " · no Iniciar: " + Dentro(Windhawk.StartMod));
        Linha("  Jeito original guardado: " + Tenta(() =>
            File.Exists(Path.Combine(Snapshot.DataDir, "como-era-antes.json"))
                ? "sim, desde " + File.GetCreationTime(Path.Combine(Snapshot.DataDir, "como-era-antes.json")).ToString("dd/MM/yyyy") : "não"));
        return string.Join(Environment.NewLine, l);
    }

    [DllImport("user32.dll")] static extern uint GetDpiForSystem();

    static string Dentro(string mod) => Conferencia.Carregada(mod) switch { true => "carregada", false => "NÃO CARREGOU", _ => "não dá para saber agora" };
    static string Liga(bool b) => b ? "ligado" : "desligado";
    static string Sim(bool b) => b ? "sim" : "não";

    /// <summary>Troca a pasta do usuário por %USERPROFILE%, para o nome não aparecer.</summary>
    static string Anonimo(string caminho)
    {
        var perfil = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        return perfil.Length > 0 ? caminho.Replace(perfil, "%USERPROFILE%", StringComparison.OrdinalIgnoreCase) : caminho;
    }
}
