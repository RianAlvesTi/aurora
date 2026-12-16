using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Aurora.Core;

/// <summary>Um símbolo para desenhar por cima da pasta (desenho da fonte de ícones do próprio Windows).</summary>
public sealed record FolderSymbol(string Name, string Glyph);

/// <summary>Uma cor de pasta.</summary>
public sealed record FolderColor(string Name, Color Color)
{
    public SolidColorBrush Brush => new(Color);
}

/// <summary>
/// Desenha ícones de pasta originais do Aurora: formato de pasta moderno, na cor escolhida,
/// com um símbolo opcional, e salva como arquivo .ico em vários tamanhos.
/// </summary>
public static class IconMaker
{
    public static readonly FolderColor[] Colors =
    [
        new("Amarelo", Color.FromRgb(0xF2, 0xB8, 0x3B)),
        new("Laranja", Color.FromRgb(0xF0, 0x80, 0x3C)),
        new("Vermelho", Color.FromRgb(0xE5, 0x48, 0x4D)),
        new("Rosa", Color.FromRgb(0xE8, 0x6B, 0x9F)),
        new("Roxo", Color.FromRgb(0x8E, 0x6C, 0xE0)),
        new("Lavanda", Color.FromRgb(0xA9, 0x9B, 0xE8)),
        new("Azul", Color.FromRgb(0x3E, 0x8B, 0xF0)),
        new("Céu", Color.FromRgb(0x5C, 0xC0, 0xF2)),
        new("Turquesa", Color.FromRgb(0x2B, 0xB3, 0xA5)),
        new("Verde", Color.FromRgb(0x4C, 0xB8, 0x6A)),
        new("Grafite", Color.FromRgb(0x5B, 0x63, 0x70)),
        new("Gelo", Color.FromRgb(0xC9, 0xD3, 0xDE)),
    ];

    // Desenhos da fonte "Segoe Fluent Icons", que já vem no Windows 11.
    public static readonly FolderSymbol[] Symbols =
    [
        new("Nenhum", ""),
        new("Jogos", ""),
        new("Vídeos", ""),
        new("Música", ""),
        new("Imagens", ""),
        new("Código", ""),
        new("Documentos", ""),
        new("Downloads", ""),
        new("Estrela", ""),
        new("Coração", ""),
        new("Trabalho", ""),
        new("Estudos", ""),
        new("Nuvem", ""),
        new("Internet", ""),
        new("Casa", ""),
        new("Pessoa", ""),
        new("Compras", ""),
        new("Raio", ""),
        new("Arte", ""),
        new("Câmera", ""),
        new("Livros", ""),
        new("Cadeado", ""),
        new("Configurações", ""),
    ];

    static readonly Typeface SymbolFont = new(new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"),
        FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);

    /// <summary>Desenha a pasta no tamanho pedido (em pixels).</summary>
    public static BitmapSource Render(Color c, string glyph, int size)
    {
        var dv = new DrawingVisual();
        using (var dc = dv.RenderOpen())
        {
            dc.PushTransform(new ScaleTransform(size / 256.0, size / 256.0));
            var back = SystemSettings.Shade(c, -0.22);
            var light = SystemSettings.Shade(c, 0.22);

            // Sombra suave embaixo
            dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(46, 0, 0, 0)), null, new Rect(20, 66, 220, 172), 22, 22);
            // Parte de trás com a "aba"
            var traseira = new SolidColorBrush(back);
            dc.DrawRoundedRectangle(traseira, null, new Rect(14, 30, 100, 50), 16, 16);
            dc.DrawRoundedRectangle(traseira, null, new Rect(14, 48, 228, 176), 20, 20);
            // Folha de papel aparecendo
            dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(235, 250, 250, 252)), null, new Rect(30, 62, 196, 80), 12, 12);
            // Frente com degradê
            var frente = new LinearGradientBrush(light, c, new Point(0, 0), new Point(0, 1));
            dc.DrawRoundedRectangle(frente, null, new Rect(14, 82, 228, 146), 20, 20);
            // Brilho fino no topo da frente
            dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(70, 255, 255, 255)), null, new Rect(22, 86, 212, 6), 3, 3);

            if (glyph != "" && size >= 32)
            {
                // Símbolo claro em pasta escura; escuro em pasta clara.
                double lum = (0.299 * c.R + 0.587 * c.G + 0.114 * c.B) / 255;
                var cor = lum > 0.72 ? Color.FromArgb(200, 40, 46, 56) : Color.FromArgb(240, 255, 255, 255);
                var ft = new FormattedText(glyph, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                    SymbolFont, 82, new SolidColorBrush(cor), 1.0);
                dc.DrawText(ft, new Point(128 - ft.Width / 2, 156 - ft.Height / 2));
            }
            dc.Pop();
        }
        var bmp = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
        bmp.Render(dv);
        bmp.Freeze();
        return bmp;
    }

    /// <summary>Gera o arquivo .ico (16 a 256 pixels) e devolve o caminho.</summary>
    public static string Save(Color c, FolderSymbol symbol)
    {
        var dir = Path.Combine(Snapshot.DataDir, "icones");
        Directory.CreateDirectory(dir);
        var name = $"pasta-{c.R:X2}{c.G:X2}{c.B:X2}-{(symbol.Glyph == "" ? "simples" : ((int)symbol.Glyph[0]).ToString("X4"))}.ico";
        var path = Path.Combine(dir, name);
        if (File.Exists(path)) return path;

        int[] sizes = [16, 24, 32, 48, 64, 256];
        var images = sizes.Select(s =>
        {
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(Render(c, symbol.Glyph, s)));
            using var ms = new MemoryStream();
            enc.Save(ms);
            return ms.ToArray();
        }).ToList();

        // Formato .ico: cabeçalho, uma ficha por tamanho e as imagens PNG.
        using var fs = File.Create(path);
        using var w = new BinaryWriter(fs);
        w.Write((short)0); w.Write((short)1); w.Write((short)sizes.Length);
        int offset = 6 + 16 * sizes.Length;
        for (int i = 0; i < sizes.Length; i++)
        {
            w.Write((byte)(sizes[i] >= 256 ? 0 : sizes[i]));
            w.Write((byte)(sizes[i] >= 256 ? 0 : sizes[i]));
            w.Write((byte)0); w.Write((byte)0);
            w.Write((short)1); w.Write((short)32);
            w.Write(images[i].Length);
            w.Write(offset);
            offset += images[i].Length;
        }
        foreach (var img in images) w.Write(img);
        return path;
    }
}
