using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Aurora.Core;

public sealed record AccentChoice(string Name, Color Color)
{
    public SolidColorBrush Brush => new(Color);
}

/// <summary>
/// Um visual pronto: cores, papel de parede em degradê gerado pela própria Aurora e, se tiver,
/// barra, Iniciar e Alt+Tab (null = não mexe naquela parte).
/// </summary>
public sealed record Preset(string Name, string Description, bool Dark, Color Accent, bool Transparency,
    bool IconsLeft, Color[] Wallpaper)
{
    public string? Barra { get; init; }
    public string? Iniciar { get; init; }
    public string? AltTabEstilo { get; init; }
    public string? AltTabFundo { get; init; }
    public bool AccentOnTaskbar { get; init; }
    public string? Cursor { get; init; }
    public int? CursorSize { get; init; }
    /// <summary>Visual vindo de um arquivo (de um amigo ou salvo antes).</summary>
    public bool FromFile { get; init; }
    public bool Sombras { get; init; } = true;
    /// <summary>Papel de parede guardado junto com o visual (só em "Meus visuais").</summary>
    public string? Imagem { get; init; }
    public bool? PapelAnimado { get; init; }

    public Brush Preview
    {
        get
        {
            if (Wallpaper.Length < 3) // visual de arquivo sem degradê: mostra a cor de destaque
                return new LinearGradientBrush(Dark ? Color.FromRgb(0x18, 0x19, 0x22) : Color.FromRgb(0xEE, 0xEE, 0xF2), Accent, 30);
            var b = new LinearGradientBrush(Wallpaper[0], Wallpaper[1], 30);
            b.GradientStops.Insert(1, new GradientStop(Wallpaper[2], 0.55));
            return b;
        }
    }
}

public static class Presets
{
    public static readonly AccentChoice[] Accents =
    [
        new("Azul-névoa", Color.FromRgb(0x4F, 0x86, 0xE8)),
        new("Lavanda", Color.FromRgb(0x8B, 0x78, 0xD0)),
        new("Rosa", Color.FromRgb(0xD9, 0x6C, 0x93)),
        new("Coral", Color.FromRgb(0xE0, 0x7A, 0x52)),
        new("Âmbar", Color.FromRgb(0xC9, 0x95, 0x2E)),
        new("Sálvia", Color.FromRgb(0x5E, 0xA2, 0x7F)),
        new("Turquesa", Color.FromRgb(0x2F, 0x9C, 0xAB)),
        new("Grafite", Color.FromRgb(0x6B, 0x73, 0x80)),
    ];

    static Color C(uint rgb) => Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);

    public static readonly Preset[] All =
    [
        new("Aurora Noite", "Escuro, aurora na barra, no Iniciar e no Alt+Tab", Dark: true, C(0x8B78D0), Transparency: true, IconsLeft: false,
            [C(0x0A0C1A), C(0x1A1238), C(0x2BB59A), C(0x5B47C8), C(0xB0509F)])
        { Barra = "Aurora_Boreal", Iniciar = "Aurora_Boreal", AltTabEstilo = "Circulo", AltTabFundo = "Fosco" },
        new("Grafite", "Escuro, lavanda e vidro na sua cor", Dark: true, C(0x8B78D0), Transparency: true, IconsLeft: false,
            [C(0x14161F), C(0x221C33), C(0x3B3170), C(0x1F3B63), C(0x55306A)])
        { Barra = "Aurora_Vidro", Iniciar = "Aurora_Vidro", AltTabEstilo = "Fileira", AltTabFundo = "Destaque" },
        new("Névoa", "Claro, azul suave e vidro", Dark: false, C(0x4F86E8), Transparency: true, IconsLeft: false,
            [C(0xDCE6F7), C(0xEDE3F5), C(0x9DBBF0), C(0xC9B6EC), C(0xF3D5E2)])
        { Barra = "", Iniciar = "", AltTabEstilo = "Carrossel", AltTabFundo = "Desfocado" },
        new("Areia", "Claro e quente, discreto", Dark: false, C(0xE07A52), Transparency: true, IconsLeft: false,
            [C(0xF4E9DD), C(0xF6DCCB), C(0xF0B48F), C(0xE9C9A8), C(0xF5D0C4)])
        { Barra = "", Iniciar = "", AltTabEstilo = "Icones", AltTabFundo = "Transparente" },
    ];

    /// <summary>Desenha um papel de parede em degradê no tamanho da tela e salva como PNG.</summary>
    public static string MakeWallpaper(Preset p)
    {
        int w = Native.GetSystemMetrics(0), h = Native.GetSystemMetrics(1);
        if (w < 800 || h < 600) { w = 1920; h = 1080; }

        var dv = new DrawingVisual();
        using (var dc = dv.RenderOpen())
        {
            dc.DrawRectangle(new LinearGradientBrush(p.Wallpaper[0], p.Wallpaper[1], new Point(0, 0), new Point(1, 1)),
                null, new Rect(0, 0, w, h));
            void Blob(Color c, double x, double y, double r)
            {
                var b = new RadialGradientBrush();
                b.GradientStops.Add(new GradientStop(Color.FromArgb(190, c.R, c.G, c.B), 0));
                b.GradientStops.Add(new GradientStop(Color.FromArgb(70, c.R, c.G, c.B), 0.55));
                b.GradientStops.Add(new GradientStop(Color.FromArgb(0, c.R, c.G, c.B), 1));
                dc.DrawEllipse(b, null, new Point(x * w, y * h), r * w, r * w);
            }
            Blob(p.Wallpaper[2], 0.18, 0.22, 0.48);
            Blob(p.Wallpaper[3], 0.86, 0.72, 0.52);
            Blob(p.Wallpaper[4], 0.52, 1.05, 0.40);
        }

        var bmp = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
        bmp.Render(dv);
        var dir = Path.Combine(Snapshot.DataDir, "papeis-de-parede");
        Directory.CreateDirectory(dir);
        var nome = Visuais.NomeDeArquivo(p.Name); // o nome pode vir do arquivo de outra pessoa
        // Nome com data e hora: o Windows às vezes guarda a imagem antiga se o nome for igual.
        var file = Path.Combine(dir, $"{nome}-{DateTime.Now:yyyyMMdd-HHmmss}.png");
        foreach (var old in Directory.GetFiles(dir, nome + "-*.png"))
            try { File.Delete(old); } catch (IOException) { }
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(bmp));
        using (var fs = File.Create(file)) enc.Save(fs);
        return file;
    }
}
