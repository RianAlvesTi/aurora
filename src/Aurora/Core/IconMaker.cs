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

public enum FolderStyle { Moderna, Suave, Plana }
public enum SymbolTint { Automatica, Branca, Escura, DaCor }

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
        new("Viagem", ""),
        new("Carro", ""),
        new("Microfone", ""),
        new("Fones", ""),
        new("Agenda", ""),
        new("E-mail", ""),
        new("Telefone", ""),
        new("Bandeira", ""),
        new("Etiqueta", ""),
        new("Local", ""),
        new("Importante", ""),
        new("Histórico", ""),
        new("Quebra-cabeça", ""),
        new("Pincel", ""),
        new("Banco", ""),
        new("Pessoas", ""),
        new("Energia", ""),
        new("Lixeira", ""),
        new("Cadeado", ""),
        new("Configurações", ""),
    ];

    static readonly Typeface SymbolFont = new(new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"),
        FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);

    /// <summary>Desenha a pasta no tamanho pedido (em pixels).</summary>
    public static BitmapSource Render(Color c, string glyph, int size,
        FolderStyle style = FolderStyle.Moderna, SymbolTint tint = SymbolTint.Automatica)
    {
        var dv = new DrawingVisual();
        using (var dc = dv.RenderOpen())
        {
            dc.PushTransform(new ScaleTransform(size / 256.0, size / 256.0));
            Color simboloAuto;
            switch (style)
            {
                case FolderStyle.Suave:
                {
                    // Tons claros e cantos bem redondos; o símbolo fica "gravado" num tom mais escuro.
                    var tras = SystemSettings.Shade(c, 0.05);
                    dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(34, 0, 0, 0)), null, new Rect(18, 62, 222, 176), 34, 34);
                    var traseira = new SolidColorBrush(tras);
                    dc.DrawRoundedRectangle(traseira, null, new Rect(14, 34, 96, 48), 22, 22);
                    dc.DrawRoundedRectangle(traseira, null, new Rect(14, 50, 228, 176), 32, 32);
                    var frente = new LinearGradientBrush(SystemSettings.Shade(c, 0.45), SystemSettings.Shade(c, 0.2), new Point(0, 0), new Point(0, 1));
                    dc.DrawRoundedRectangle(frente, null, new Rect(14, 76, 228, 152), 30, 30);
                    dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(90, 255, 255, 255)), null, new Rect(30, 80, 196, 5), 2.5, 2.5);
                    simboloAuto = WithAlpha(SystemSettings.Shade(c, -0.3), 215);
                    break;
                }
                case FolderStyle.Plana:
                {
                    // Uma cor só, sem sombra nem brilho: bem minimalista.
                    var traseira = new SolidColorBrush(SystemSettings.Shade(c, -0.15));
                    dc.DrawRoundedRectangle(traseira, null, new Rect(14, 36, 92, 44), 10, 10);
                    dc.DrawRoundedRectangle(traseira, null, new Rect(14, 52, 228, 172), 12, 12);
                    dc.DrawRoundedRectangle(new SolidColorBrush(c), null, new Rect(14, 80, 228, 144), 12, 12);
                    simboloAuto = AutoContrast(c);
                    break;
                }
                default:
                {
                    var back = SystemSettings.Shade(c, -0.22);
                    var light = SystemSettings.Shade(c, 0.22);
                    dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(46, 0, 0, 0)), null, new Rect(20, 66, 220, 172), 22, 22);
                    var traseira = new SolidColorBrush(back);
                    dc.DrawRoundedRectangle(traseira, null, new Rect(14, 30, 100, 50), 16, 16);
                    dc.DrawRoundedRectangle(traseira, null, new Rect(14, 48, 228, 176), 20, 20);
                    dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(235, 250, 250, 252)), null, new Rect(30, 62, 196, 80), 12, 12);
                    var frente = new LinearGradientBrush(light, c, new Point(0, 0), new Point(0, 1));
                    dc.DrawRoundedRectangle(frente, null, new Rect(14, 82, 228, 146), 20, 20);
                    dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(70, 255, 255, 255)), null, new Rect(22, 86, 212, 6), 3, 3);
                    simboloAuto = AutoContrast(c);
                    break;
                }
            }

            if (glyph != "" && size >= 32)
            {
                var cor = tint switch
                {
                    SymbolTint.Branca => Color.FromArgb(242, 255, 255, 255),
                    SymbolTint.Escura => Color.FromArgb(215, 32, 36, 44),
                    SymbolTint.DaCor => WithAlpha(SystemSettings.Shade(c, -0.45), 230),
                    _ => simboloAuto,
                };
                var ft = new FormattedText(glyph, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                    SymbolFont, 82, new SolidColorBrush(cor), 1.0);
                dc.DrawText(ft, new Point(128 - ft.Width / 2, 154 - ft.Height / 2));
            }
            dc.Pop();
        }
        var bmp = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
        bmp.Render(dv);
        bmp.Freeze();
        return bmp;
    }

    static Color WithAlpha(Color c, byte a) => Color.FromArgb(a, c.R, c.G, c.B);

    /// <summary>Símbolo claro em pasta escura; escuro em pasta clara.</summary>
    static Color AutoContrast(Color c)
    {
        double lum = (0.299 * c.R + 0.587 * c.G + 0.114 * c.B) / 255;
        return lum > 0.72 ? Color.FromArgb(200, 40, 46, 56) : Color.FromArgb(240, 255, 255, 255);
    }

    /// <summary>Cor a partir de "tom" (0–360) e "claridade" (0–1), com saturação agradável.</summary>
    public static Color FromHue(double hue, double light)
    {
        double s = 0.72, l = Math.Clamp(light, 0.15, 0.9);
        double q = l < 0.5 ? l * (1 + s) : l + s - l * s, p = 2 * l - q, h = (hue % 360) / 360.0;
        double Ch(double t)
        {
            if (t < 0) t += 1; if (t > 1) t -= 1;
            return t < 1 / 6.0 ? p + (q - p) * 6 * t : t < 0.5 ? q : t < 2 / 3.0 ? p + (q - p) * (2 / 3.0 - t) * 6 : p;
        }
        return Color.FromRgb((byte)Math.Round(Ch(h + 1 / 3.0) * 255), (byte)Math.Round(Ch(h) * 255), (byte)Math.Round(Ch(h - 1 / 3.0) * 255));
    }

    /// <summary>Gera o arquivo .ico (16 a 256 pixels) e devolve o caminho.</summary>
    public static string Save(Color c, FolderSymbol symbol, FolderStyle style = FolderStyle.Moderna,
        SymbolTint tint = SymbolTint.Automatica)
    {
        var dir = Path.Combine(Snapshot.DataDir, "icones");
        Directory.CreateDirectory(dir);
        var name = $"pasta2-{style}-{c.R:X2}{c.G:X2}{c.B:X2}-{(symbol.Glyph == "" ? "simples" : ((int)symbol.Glyph[0]).ToString("X4"))}-{tint}.ico".ToLowerInvariant();
        var path = Path.Combine(dir, name);
        if (File.Exists(path)) return path;

        int[] sizes = [16, 24, 32, 48, 64, 256];
        // Tamanhos pequenos no formato clássico (o Explorador nem sempre aceita PNG neles); 256 em PNG.
        var images = sizes.Select(s => s >= 256
            ? Png(Render(c, symbol.Glyph, s, style, tint))
            : Dib(Render(c, symbol.Glyph, s, style, tint), s)).ToList();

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

    static byte[] Png(BitmapSource img)
    {
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(img));
        using var ms = new MemoryStream();
        enc.Save(ms);
        return ms.ToArray();
    }

    /// <summary>Imagem de ícone clássica: cabeçalho BMP, pixels BGRA de baixo para cima e máscara vazia.</summary>
    static byte[] Dib(BitmapSource img, int s)
    {
        var bgra = new FormatConvertedBitmap(img, PixelFormats.Bgra32, null, 0);
        var px = new byte[s * s * 4];
        bgra.CopyPixels(px, s * 4, 0);
        int maskStride = ((s + 31) / 32) * 4;
        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms);
        w.Write(40); w.Write(s); w.Write(s * 2);         // tamanho do cabeçalho, largura, altura (cor + máscara)
        w.Write((short)1); w.Write((short)32); w.Write(0); // planos, bits, sem compressão
        w.Write(s * s * 4 + maskStride * s); w.Write(0); w.Write(0); w.Write(0); w.Write(0);
        for (int y = s - 1; y >= 0; y--) w.Write(px, y * s * 4, s * 4);
        w.Write(new byte[maskStride * s]);
        w.Flush();
        return ms.ToArray();
    }
}
