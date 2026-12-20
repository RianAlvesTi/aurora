using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.VisualBasic.FileIO;

namespace Aurora.Core;

/// <summary>Um visual salvo pela pessoa: nome, escolhas, papel de parede próprio e uma miniatura.</summary>
public sealed record MeuVisual(string Nome, string Pasta, Preset Visual, ImageSource? Previa)
{
    public string Resumo => (Visual.Dark ? "Escuro" : "Claro") + (Visual.PapelAnimado == true ? ", aurora animada" : "");
}

/// <summary>
/// "Meus visuais": cada visual fica numa pasta própria em %APPDATA%\Aurora\Meus visuais, com as escolhas
/// (visual.aurora), uma cópia do papel de parede e a miniatura (previa.png). Continua guardado mesmo
/// quando a Aurora é desinstalada.
/// </summary>
public static class MeusVisuais
{
    const string ArqVisual = "visual.aurora", ArqPrevia = "previa.png";
    public const int MaxNome = 40;

    public static string Raiz { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Aurora", "Meus visuais");

    /// <summary>Todos os visuais salvos, em ordem alfabética. Pula o que estiver estragado.</summary>
    public static List<MeuVisual> Listar()
    {
        var lista = new List<MeuVisual>();
        if (!Directory.Exists(Raiz)) return lista;
        foreach (var pasta in Directory.GetDirectories(Raiz))
            if (Visuais.Abrir(Path.Combine(pasta, ArqVisual), meu: true) is { } p)
                lista.Add(new MeuVisual(p.Name, pasta, p, LerPrevia(Path.Combine(pasta, ArqPrevia))));
        return [.. lista.OrderBy(v => v.Nome, StringComparer.CurrentCultureIgnoreCase)];
    }

    public static MeuVisual? Achar(string nome) =>
        Listar().FirstOrDefault(v => v.Nome.Equals(nome.Trim(), StringComparison.CurrentCultureIgnoreCase));

    /// <summary>
    /// Guarda um visual novo ou, se a pasta de um que já existe for dada, troca o conteúdo dele.
    /// imagem = papel de parede para copiar (null = nenhum: degradê ou sem imagem).
    /// </summary>
    public static void Salvar(Visuais.Arquivo v, string? imagem, BitmapSource previa, string? pasta = null)
    {
        bool nova = pasta == null;
        pasta ??= Path.Combine(Raiz, DateTime.Now.ToString("yyyyMMdd-HHmmss-fff"));
        Directory.CreateDirectory(pasta);
        try
        {
            v.Papel = imagem == null ? null : CopiarPapel(imagem, pasta);
            using (var fs = File.Create(Path.Combine(pasta, ArqPrevia)))
            {
                var enc = new PngBitmapEncoder();
                enc.Frames.Add(BitmapFrame.Create(previa));
                enc.Save(fs);
            }
            Visuais.Salvar(Path.Combine(pasta, ArqVisual), v); // por último: sem ele a pasta não aparece na lista
        }
        catch (Exception) when (nova)
        {
            try { Directory.Delete(pasta, true); } catch (Exception) { }
            throw;
        }
        // Imagens antigas deste visual, menos a que estiver na tela agora.
        var naTela = Native.GetWallpaper();
        foreach (var velha in Directory.GetFiles(pasta, "papel-*"))
            if (Path.GetFileName(velha) != v.Papel && !velha.Equals(naTela, StringComparison.OrdinalIgnoreCase))
                try { File.Delete(velha); } catch (IOException) { }
    }

    static string CopiarPapel(string imagem, string pasta)
    {
        if (Path.GetDirectoryName(imagem)?.Equals(pasta, StringComparison.OrdinalIgnoreCase) == true) return Path.GetFileName(imagem);
        var ext = Path.GetExtension(imagem).ToLowerInvariant();
        if (ext.Length is < 2 or > 6 || !ext.Skip(1).All(char.IsAsciiLetterOrDigit)) ext = ".jpg";
        var nome = $"papel-{DateTime.Now:yyyyMMdd-HHmmss}{ext}"; // nome novo: o Windows guarda a imagem antiga se o nome repetir
        File.Copy(imagem, Path.Combine(pasta, nome), true);
        return nome;
    }

    /// <summary>A imagem que está na tela agora, ou a cópia que o Windows guarda se a original sumiu.</summary>
    public static string? PapelDeAgora()
    {
        var atual = Native.GetWallpaper();
        if (atual.Length == 0) return null; // cor lisa
        if (File.Exists(atual)) return atual;
        var copia = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            @"Microsoft\Windows\Themes\TranscodedWallpaper");
        return File.Exists(copia) ? copia : null;
    }

    public static void Renomear(MeuVisual m, string nome)
    {
        var arq = Path.Combine(m.Pasta, ArqVisual);
        var v = Visuais.Ler(arq) ?? throw new InvalidDataException("o visual está estragado");
        v.Nome = nome;
        Visuais.Salvar(arq, v);
    }

    /// <summary>Arquivo .aurora para um amigo: só as escolhas, sem a imagem do papel de parede.</summary>
    public static void Exportar(MeuVisual m, string destino)
    {
        var v = Visuais.Ler(Path.Combine(m.Pasta, ArqVisual)) ?? throw new InvalidDataException("o visual está estragado");
        v.Papel = null;
        v.PapelAnimado = null;
        Visuais.Salvar(destino, v);
    }

    /// <summary>Manda o visual para a Lixeira. Se a imagem dele está na tela, ela continua lá (numa cópia).</summary>
    public static void Apagar(MeuVisual m)
    {
        var naTela = Native.GetWallpaper();
        if (naTela.StartsWith(m.Pasta + "\\", StringComparison.OrdinalIgnoreCase) && File.Exists(naTela))
        {
            var dir = Path.Combine(Snapshot.DataDir, "papeis-de-parede");
            Directory.CreateDirectory(dir);
            var copia = Path.Combine(dir, Path.GetFileName(naTela));
            File.Copy(naTela, copia, true);
            Native.SetWallpaper(copia);
        }
        FileSystem.DeleteDirectory(m.Pasta, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin);
    }

    static ImageSource? LerPrevia(string arquivo)
    {
        try
        {
            var img = new BitmapImage();
            img.BeginInit();
            img.CacheOption = BitmapCacheOption.OnLoad;          // não deixa o arquivo preso
            img.CreateOptions = BitmapCreateOptions.IgnoreImageCache; // a miniatura pode ter mudado
            img.UriSource = new Uri(arquivo);
            img.EndInit();
            img.Freeze();
            return img;
        }
        catch (Exception) { return null; }
    }
}
