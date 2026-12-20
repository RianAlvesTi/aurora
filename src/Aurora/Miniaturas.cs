using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;

namespace Aurora;

/// <summary>
/// Desenhos pequenos que mostram cada opção do painel antes de escolher: o Menu Iniciar, o tema, a posição da barra
/// e o fundo do Alt+Tab. Tudo é desenhado na hora (nada de imagens prontas) e sai "congelado", leve para a lista.
/// </summary>
public static partial class Miniaturas
{
    public const double W = 112, H = 76;

    static readonly Color[] Apps = [Cor("#5AA9E6"), Cor("#7FC8A9"), Cor("#F2B84B"), Cor("#E27D8B"), Cor("#9B8AFB"), Cor("#6EC5D8"), Cor("#E9965A")];

    static Color Cor(string hex) => (Color)ColorConverter.ConvertFromString(hex);
    static SolidColorBrush P(string hex) => new(Cor(hex));
    static SolidColorBrush P(Color c, byte alfa = 255) => new(Color.FromArgb(alfa, c.R, c.G, c.B));

    static LinearGradientBrush Faixa(Point de, Point ate, params (Color Cor, double Onde)[] pontos) =>
        new(new GradientStopCollection(pontos.Select(p => new GradientStop(p.Cor, p.Onde))), de, ate);

    /// <summary>O mesmo papel de parede de mentirinha da lista da barra.</summary>
    static LinearGradientBrush Papel() =>
        Faixa(new Point(0, 0), new Point(1, 1), (Cor("#2F6F8F"), 0), (Cor("#7C63A8"), 0.6), (Cor("#C0708A"), 1));

    static ImageSource Desenhar(Action<DrawingContext> desenho) => Desenhar(W, H, desenho);

    static ImageSource Desenhar(double w, double h, Action<DrawingContext> desenho)
    {
        var g = new DrawingGroup();
        using (var dc = g.Open())
        {
            dc.PushClip(new RectangleGeometry(new Rect(0, 0, w, h), 7, 7));
            dc.DrawRectangle(Papel(), null, new Rect(0, 0, w, h));
            desenho(dc);
            dc.Pop();
        }
        var img = new DrawingImage(g);
        img.Freeze();
        return img;
    }

    static void Caixa(DrawingContext dc, Brush? cor, double x, double y, double w, double h, double raio = 0, Brush? borda = null, double grossura = 1) =>
        dc.DrawRoundedRectangle(cor, borda == null ? null : new Pen(borda, grossura), new Rect(x, y, w, h), raio, raio);

    static void Barra(DrawingContext dc, bool escuro = true)
    {
        Caixa(dc, P(escuro ? "#D01C1C20" : "#E0EEEEF2"), 0, H - 9, W, 9);
        for (int i = 0; i < 5; i++) Caixa(dc, P(Apps[i]), (W - 5 * 8) / 2 + i * 8 + 1.5, H - 7, 5, 5, 1.2);
        Caixa(dc, P(escuro ? "#B0FFFFFF" : "#B0303036"), W - 14, H - 5.5, 10, 2, 1);
    }

    // ------------------------------------------------------------------ Menu Iniciar

    /// <summary>
    /// modelo: "tudo" (fixados e recomendados), "redondo" (ícones grandes), "vidro", "busca", "lancador" ou "lancador-embaixo".
    /// cores: painel, caixa de pesquisa, detalhe e borda; "acento" = a cor de destaque da pessoa. brilho: "linha", "aurora" ou nada.
    /// </summary>
    public static ImageSource Iniciar(string modelo, string[] cores, Color acento, string? brilho = null) => Desenhar(dc =>
    {
        Brush B(int i) => cores[i] == "acento" ? P(Core.SystemSettings.Shade(acento, -0.5), 0xC0) : P(cores[i]);
        Brush painel = B(0), caixa = B(1), detalhe = B(2), borda = B(3);
        Barra(dc);

        void Icones(double x, double y, int colunas, int linhas, double tam, double passoX, double passoY, double raio)
        {
            for (int l = 0; l < linhas; l++)
                for (int c = 0; c < colunas; c++)
                    Caixa(dc, P(Apps[(l * 3 + c) % Apps.Length]), x + c * passoX, y + l * passoY, tam, tam, raio);
        }

        switch (modelo)
        {
            case "busca":
                Caixa(dc, painel, 22, 46, 68, 16, 4, borda, 0.8);
                Caixa(dc, caixa, 26, 50, 60, 8, 4);
                dc.DrawEllipse(null, new Pen(detalhe, 1.1), new Point(31, 53.6), 1.7, 1.7);
                dc.DrawLine(new Pen(detalhe, 1.1), new Point(32.3, 54.9), new Point(33.8, 56.4));
                break;
            case "lancador" or "lancador-embaixo":
                double ly = modelo == "lancador" ? 7 : 16;
                Caixa(dc, painel, 16, ly, 80, 48, 7, borda, 0.8);
                Caixa(dc, caixa, 22, ly + 5, 68, 6, 3);
                Icones(24.5, ly + 15, 5, 3, 8, 13.8, 10.5, 2.4);
                break;
            case "redondo":
                Caixa(dc, painel, 30, 4, 52, 60, 8, borda, 1.2);
                Caixa(dc, caixa, 35, 9, 42, 7, 3.5);
                Icones(36.5, 21, 3, 3, 10, 14.5, 13, 3);
                break;
            default:
                bool tudo = modelo == "tudo";
                Caixa(dc, painel, 28, 4, 56, 60, 5, borda, 0.8);
                if (brilho == "aurora")
                    dc.DrawRoundedRectangle(Faixa(new Point(0, 0), new Point(1, 1), (Cor("#9034D3B0"), 0),
                        (Color.FromArgb(0x80, acento.R, acento.G, acento.B), 0.3), (Cor("#00C86BE0"), 0.7)), null, new Rect(28, 4, 56, 60), 5, 5);
                if (brilho == "linha")
                    dc.DrawRoundedRectangle(Faixa(new Point(0, 0), new Point(1, 0), (Cor("#34D3B0"), 0), (acento, 0.5), (Cor("#C86BE0"), 1)),
                        null, new Rect(30, 4, 52, 2.2), 1, 1);
                Caixa(dc, caixa, 32, 9, 48, 6, 3);
                Icones(34, 20, 5, tudo ? 2 : 3, 6, 9.6, 9.5, 1.6);
                if (tudo)
                {
                    Caixa(dc, detalhe, 33, 40, 14, 1.8, 0.9);
                    for (int i = 0; i < 4; i++)
                    {
                        double x = 33 + i % 2 * 24, y = 44.5 + i / 2 * 5.5;
                        Caixa(dc, P(Apps[i + 2]), x, y, 3.6, 3.6, 0.8);
                        Caixa(dc, detalhe, x + 5, y + 1.1, 13, 1.4, 0.7);
                    }
                }
                Caixa(dc, caixa, 28, 57, 56, 0.6);
                dc.DrawEllipse(detalhe, null, new Point(35, 60.5), 1.7, 1.7);
                Caixa(dc, detalhe, 75, 59.2, 2.6, 2.6, 1.3);
                break;
        }
    });

    /// <summary>Organização do Iniciar: quantas linhas de apps fixados e quantas de recomendações.</summary>
    public static ImageSource Organizacao(int fixados, int recomendados, bool escuro, Color acento) => Desenhar(dc =>
    {
        Barra(dc, escuro);
        Brush painel = P(escuro ? "#F02A2A2F" : "#F0F4F4F7"), linha = P(escuro ? "#70FFFFFF" : "#70303036");
        Caixa(dc, painel, 26, 3, 60, 62, 5);
        Caixa(dc, P(escuro ? "#FF3B3B42" : "#FFFFFFFF"), 30, 7, 52, 5, 2.5);
        double y = 16;
        for (int l = 0; l < fixados; l++, y += 8)
            for (int c = 0; c < 6; c++) Caixa(dc, P(Apps[(l * 3 + c) % Apps.Length]), 31 + c * 8.8, y, 5.4, 5.4, 1.4);
        Caixa(dc, P(acento), 31, y + 0.5, 18, 1.8, 0.9);
        y += 5;
        for (int l = 0; l < recomendados; l++, y += 6)
            for (int c = 0; c < 2; c++)
            {
                Caixa(dc, P(Apps[(l + c + 2) % Apps.Length]), 31 + c * 26, y, 4, 4, 1);
                Caixa(dc, linha, 37 + c * 26, y + 1.2, 16, 1.6, 0.8);
            }
    });

    // ------------------------------------------------------------------ tema e barra

    public static ImageSource Tema(bool escuro, Color acento) => Desenhar(dc =>
    {
        Barra(dc, escuro);
        Brush linha = P(escuro ? "#FF5A5D68" : "#FFC4C6CF");
        Caixa(dc, P(escuro ? "#FF202024" : "#FFF7F7FA"), 18, 9, 76, 48, 5);
        Caixa(dc, P(escuro ? "#FFE8E8EC" : "#FF222226"), 24, 15, 26, 2.6, 1.3);
        Caixa(dc, linha, 24, 24, 56, 2.6, 1.3);
        Caixa(dc, linha, 24, 31, 42, 2.6, 1.3);
        Caixa(dc, P(acento), 24, 42, 22, 9, 2.5);
        Caixa(dc, P(escuro ? "#FF36373E" : "#FFE4E4EA"), 50, 42, 22, 9, 2.5);
    });

    /// <summary>A barra maior que nos outros desenhos, para ver bem onde os ícones ficam.</summary>
    public static ImageSource PosicaoBarra(bool esquerda) => Desenhar(dc =>
    {
        Caixa(dc, P("#E01C1C20"), 0, H - 22, W, 22);
        double x0 = esquerda ? 4 : (W - 5 * 13) / 2;
        for (int i = 0; i < 5; i++) Caixa(dc, P(Apps[i]), x0 + i * 13 + 2, H - 15.5, 9, 9, 2.2);
        Caixa(dc, P("#B0FFFFFF"), W - 17, H - 14, 12, 2, 1);
        Caixa(dc, P("#B0FFFFFF"), W - 17, H - 10, 12, 2, 1);
    });

    // ------------------------------------------------------------------ fundo do Alt+Tab

    public static ImageSource FundoAltTab(string fundo, Color acento)
    {
        // O que está atrás: papel de parede e janelas, embaçados ou não.
        var atras = new DrawingVisual();
        double borrao = fundo is "Fosco" or "Destaque" ? 18 : fundo == "Desfocado" ? 12 : 0;
        if (borrao > 0) atras.Effect = new BlurEffect { Radius = borrao, KernelType = KernelType.Gaussian };
        using (var dc = atras.RenderOpen())
        {
            dc.DrawRectangle(Papel(), null, new Rect(-20, -20, W + 40, H + 40)); // sobra nas beiradas, por causa do embaçado
            Caixa(dc, P("#FFF4F4F8"), 8, 6, 46, 34, 3);
            Caixa(dc, P("#FF8A8D98"), 13, 12, 30, 2.5, 1);
            Caixa(dc, P("#FFF2B84B"), 64, 34, 40, 36, 3);
            Caixa(dc, P("#FF2B2C33"), 72, 6, 30, 14, 3);
        }
        var frente = new DrawingVisual();
        using (var dc = frente.RenderOpen())
        {
            Brush tinta = fundo switch
            {
                "Fosco" => P("#B01A1B22"),
                "Desfocado" => P("#38000000"),
                "Transparente" => P("#78000000"),
                "Destaque" => P(Core.SystemSettings.Shade(acento, -0.45), 0xB0),
                _ => P("#F414151A"),
            };
            dc.DrawRectangle(tinta, null, new Rect(0, 0, W, H));
            Caixa(dc, P("#FF3A3D48"), 10, 27, 26, 20, 3, P("#50FFFFFF"), 0.8);
            Caixa(dc, P("#FF3A3D48"), 76, 27, 26, 20, 3, P("#50FFFFFF"), 0.8);
            Caixa(dc, P("#FF454957"), 34, 20, 44, 32, 3, P(acento), 1.8);
        }
        var bmp = new RenderTargetBitmap((int)W * 2, (int)H * 2, 192, 192, PixelFormats.Pbgra32);
        bmp.Render(atras);
        bmp.Render(frente);
        bmp.Freeze();
        return Desenhar(dc => dc.DrawImage(bmp, new Rect(0, 0, W, H)));
    }

    // ------------------------------------------------------------------ papel de parede

    /// <summary>Uma imagem recortada no formato das miniaturas (null = "nenhuma imagem").</summary>
    public static ImageSource Foto(ImageSource? imagem) => Desenhar(dc =>
    {
        if (imagem != null)
        {
            dc.DrawRectangle(new ImageBrush(imagem) { Stretch = Stretch.UniformToFill }, null, new Rect(0, 0, W, H));
            return;
        }
        dc.DrawRectangle(P("#FF3A3D48"), null, new Rect(0, 0, W, H));
        Caixa(dc, null, 41, 26, 30, 24, 3, P("#80FFFFFF"), 1.5);
        dc.DrawEllipse(P("#80FFFFFF"), null, new Point(49, 34), 2.4, 2.4);
        dc.DrawGeometry(P("#80FFFFFF"), null, Geometry.Parse("M 44,47 L 54,38 L 59,43 L 63,40 L 68,47 Z"));
    });

    /// <summary>O degradê de um visual pronto (5 cores: duas do fundo e três manchas).</summary>
    public static ImageSource Degrade(Color[] p) => Desenhar(dc =>
    {
        dc.DrawRectangle(new LinearGradientBrush(p[0], p[1], new Point(0, 0), new Point(1, 1)), null, new Rect(0, 0, W, H));
        void Mancha(Color c, double x, double y, double r) => dc.DrawEllipse(
            new RadialGradientBrush(Color.FromArgb(190, c.R, c.G, c.B), Color.FromArgb(0, c.R, c.G, c.B)), null, new Point(x * W, y * H), r * W, r * W);
        Mancha(p[2], 0.18, 0.22, 0.48);
        Mancha(p[3], 0.86, 0.72, 0.52);
        Mancha(p[4], 0.52, 1.05, 0.40);
    });
}
