using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace Aurora.Core;

/// <summary>
/// Limpeza da Área de Trabalho: setinha dos atalhos, ícones escondidos e o menu completo do botão direito.
/// Tudo volta no "Desfazer tudo" (o Snapshot guarda como era antes).
/// </summary>
public static class Limpeza
{
    // Com esta chave vazia o Windows 11 volta a mostrar o menu completo do botão direito (sem "Mostrar mais opções").
    const string MenuKey = @"Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}";
    // A setinha dos atalhos é o ícone número 29 desta lista (só o administrador pode trocar).
    const string ShellIcons = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\Shell Icons";

    static string SetaVazia => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Aurora", "seta-transparente.ico");

    // ------------------------------------------------------------------ menu do botão direito

    public static bool MenuCompleto
    {
        get { using var k = Registry.CurrentUser.OpenSubKey(MenuKey + @"\InprocServer32"); return k != null; }
    }

    public static void SetMenuCompleto(bool on)
    {
        if (on == MenuCompleto) return;
        if (on)
        {
            using var k = Registry.CurrentUser.CreateSubKey(MenuKey + @"\InprocServer32", true);
            k.SetValue("", "", RegistryValueKind.String);
        }
        else Registry.CurrentUser.DeleteSubKeyTree(MenuKey, false);
        PrecisaReiniciar = true;
    }

    // ------------------------------------------------------------------ setinha dos atalhos

    /// <summary>Valor atual do ícone 29 (null = setinha normal do Windows).</summary>
    public static string? Seta
    {
        get { using var k = Registry.LocalMachine.OpenSubKey(ShellIcons); return k?.GetValue("29") as string; }
    }

    public static bool SemSeta => !string.IsNullOrEmpty(Seta);

    /// <summary>Pede permissão de administrador. valor: "tirar", "voltar" ou o valor antigo para devolver.</summary>
    public static bool RequestSeta(string valor)
    {
        var psi = new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = true, Verb = "runas" };
        psi.ArgumentList.Add("--seta");
        psi.ArgumentList.Add(valor);
        try
        {
            using var p = Process.Start(psi);
            p!.WaitForExit(30_000);
            if (p.ExitCode != 0) return false;
            AtualizarCacheDeIcones();
            PrecisaReiniciar = true;
            return true;
        }
        catch (Win32Exception) { return false; } // clicou em "Não"
    }

    /// <summary>Faz o Windows desenhar os ícones de novo (sem isso ele pode continuar usando a setinha guardada).</summary>
    public static void AtualizarCacheDeIcones()
    {
        try
        {
            using var p = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "ie4uinit.exe"), "-show")
                { UseShellExecute = false, CreateNoWindow = true });
            p?.WaitForExit(10_000);
        }
        catch (Exception) { }
    }

    /// <summary>Roda só no modo com permissão de administrador.</summary>
    public static int RunElevated(string valor)
    {
        try
        {
            using var k = Registry.LocalMachine.CreateSubKey(ShellIcons, true);
            if (valor == "voltar") k.DeleteValue("29", false);
            else if (valor == "tirar")
            {
                Directory.CreateDirectory(Path.GetDirectoryName(SetaVazia)!);
                File.WriteAllBytes(SetaVazia, IconeVazio());
                // Arquivo da versão com defeito (desenhava um quadrado preto): o Windows guardava a cópia dele.
                try { File.Delete(Path.Combine(Path.GetDirectoryName(SetaVazia)!, "seta-vazia.ico")); } catch (Exception) { }
                k.SetValue("29", SetaVazia + ",0", RegistryValueKind.String);
            }
            else if (valor.Length < 400) k.SetValue("29", valor, RegistryValueKind.String); // devolve o de antes
            else return 2;
            return 0;
        }
        catch (Exception) { return 1; }
    }

    /// <summary>Um ícone totalmente transparente (16, 32 e 48 pontos) para ficar no lugar da setinha.</summary>
    static byte[] IconeVazio()
    {
        int[] tamanhos = [16, 32, 48];
        static int Mascara(int s) => (s + 31) / 32 * 4 * s; // cada linha da máscara ocupa múltiplos de 4 bytes
        int Img(int s) => 40 + s * s * 4 + Mascara(s);
        var b = new byte[6 + 16 * tamanhos.Length + tamanhos.Sum(Img)];
        using var w = new BinaryWriter(new MemoryStream(b));
        w.Write((short)0); w.Write((short)1); w.Write((short)tamanhos.Length);
        int onde = 6 + 16 * tamanhos.Length;
        foreach (var s in tamanhos)
        {
            w.Write((byte)s); w.Write((byte)s); w.Write((byte)0); w.Write((byte)0);
            w.Write((short)1); w.Write((short)32); w.Write(Img(s)); w.Write(onde);
            onde += Img(s);
        }
        onde = 6 + 16 * tamanhos.Length;
        foreach (var s in tamanhos)
        {
            w.Seek(onde, SeekOrigin.Begin);
            w.Write(40); w.Write(s); w.Write(s * 2); w.Write((short)1); w.Write((short)32); // cabeçalho da imagem
            // Cores: tudo zero (transparente). A máscara precisa ser toda 1 (= "não pinta"): quando todos os pontos têm
            // transparência zero, o Windows ignora a transparência e usa só a máscara; com máscara zero sai um quadrado preto.
            Array.Fill(b, (byte)0xFF, onde + 40 + s * s * 4, Mascara(s));
            onde += Img(s);
        }
        return b;
    }

    // ------------------------------------------------------------------ ícones da Área de Trabalho

    public static bool IconesEscondidos => Reg.GetDword(Reg.Advanced, "HideIcons") == 1;

    public static void SetIconesEscondidos(bool hide)
    {
        Reg.SetDword(Reg.Advanced, "HideIcons", hide ? 1u : 0u);
        Sincronizar();
    }

    /// <summary>Deixa os ícones da Área de Trabalho como o registro manda (o mesmo que Exibir → Mostrar ícones).</summary>
    public static void Sincronizar()
    {
        var defView = AcharDefView();
        if (defView == 0) return;
        var lista = FindWindowExW(defView, 0, "SysListView32", null);
        bool visiveis = lista != 0 && IsWindowVisible(lista);
        if (visiveis == IconesEscondidos) SendMessageW(defView, 0x0111 /*WM_COMMAND*/, 0x7402, 0);
    }

    static nint AcharDefView()
    {
        nint achado = 0;
        EnumWindows((h, _) =>
        {
            var dv = FindWindowExW(h, 0, "SHELLDLL_DefView", null);
            if (dv != 0) { achado = dv; return false; }
            return true;
        }, 0);
        return achado;
    }

    // ------------------------------------------------------------------ Explorador

    /// <summary>Menu e setinha só aparecem depois que o Explorador reinicia.</summary>
    public static bool PrecisaReiniciar { get; set; }

    /// <summary>Fecha e abre de novo o Explorador (a barra pisca e as janelas de pastas fecham).</summary>
    public static void ReiniciarExplorador()
    {
        PrecisaReiniciar = false;
        foreach (var p in Process.GetProcessesByName("explorer"))
        {
            try { if (p.SessionId == Process.GetCurrentProcess().SessionId) p.Kill(); } catch (Exception) { }
            finally { p.Dispose(); }
        }
        // Normalmente o Windows reabre sozinho; se não reabrir, abrimos.
        for (int i = 0; i < 20; i++)
        {
            Thread.Sleep(150);
            if (Process.GetProcessesByName("explorer").Length > 0) return;
        }
        Process.Start(new ProcessStartInfo("explorer.exe") { UseShellExecute = true });
    }

    // ------------------------------------------------------------------ desfazer

    /// <summary>Volta menu, setinha e ícones ao que eram antes do Aurora. Devolve o que não deu.</summary>
    public static List<string> Restore(Snapshot snap)
    {
        var problemas = new List<string>();
        if (snap.LimpezaGuardada)
        {
            try { SetMenuCompleto(snap.MenuCompletoAntes); }
            catch (Exception) { problemas.Add("menu do botão direito"); }
            if ((Seta ?? "") != (snap.SetaAntes ?? "")
                && !RequestSeta(string.IsNullOrEmpty(snap.SetaAntes) ? "voltar" : snap.SetaAntes))
                problemas.Add("setinha dos atalhos (a permissão foi negada)");
        }
        Sincronizar(); // o registro dos ícones já voltou junto com o resto
        return problemas;
    }

    delegate bool EnumProc(nint h, nint l);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc p, nint l);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern nint FindWindowExW(nint parent, nint after, string? cls, string? title);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(nint h);
    [DllImport("user32.dll")] static extern nint SendMessageW(nint h, uint m, nint w, nint l);
}
