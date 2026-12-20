using System.Windows;
using System.Windows.Media;

namespace Aurora;

/// <summary>Os desenhos dos visuais extras (os dos grupos "Mais barras" e "Mais visuais"): mais formatos de barra e de Menu Iniciar.</summary>
public static partial class Miniaturas
{
    public const double BarraW = 142, BarraH = 34;

    static Color CorDe(string nome, Color acento) => nome switch
    {
        "acento" => Core.SystemSettings.Shade(acento, -0.4),
        "acento-vivo" => acento,
        _ => Cor(nome),
    };

    /// <summary>Os formatos estão em VisuaisExtras.Barra. cores: barra, botão, botão em uso e borda.</summary>
    public static ImageSource BarraExtra(string modelo, string[] cores, Color acento) => Desenhar(BarraW, BarraH, dc =>
    {
        Color fundo = CorDe(cores[0], acento);
        Brush barra = P(fundo, fundo.A), botao = Pincel(1), uso = Pincel(2), borda = Pincel(3);
        Brush Pincel(int i) { var c = CorDe(cores[i], acento); return P(c, c.A); }
        bool clara = fundo.A > 120 && 0.3 * fundo.R + 0.59 * fundo.G + 0.11 * fundo.B > 150;
        Brush texto = P(clara ? "#C0202028" : "#D0FFFFFF");

        void Relogio(double direita, double y, Brush? cor = null)
        {
            Caixa(dc, cor ?? texto, direita - 12, y - 3, 12, 1.8, 0.9);
            Caixa(dc, cor ?? texto, direita - 9, y + 1, 9, 1.8, 0.9);
            for (int i = 0; i < 2; i++) dc.DrawEllipse(cor ?? texto, null, new Point(direita - 15.5 - i * 4.2, y), 1.2, 1.2);
        }
        // Os botões com o "app" dentro; o terceiro é o que está em uso.
        void Icones(double x, double y, int n = 5, double passo = 13, double tam = 11, double raio = 2.5)
        {
            for (int i = 0; i < n; i++)
            {
                Caixa(dc, i == 2 ? uso : botao, x + i * passo, y - tam / 2, tam, tam, raio);
                Caixa(dc, P(Apps[i]), x + i * passo + tam / 2 - 3, y - 3, 6, 6, 1.5);
            }
        }
        void ComNomes(double x, double y, int n, double raio)
        {
            for (int i = 0; i < n; i++)
            {
                Caixa(dc, i == 1 ? uso : botao, x + i * 25, y - 5.5, 23, 11, raio);
                Caixa(dc, P(Apps[i]), x + i * 25 + 3, y - 2.5, 5, 5, 1.2);
                Caixa(dc, texto, x + i * 25 + 10, y - 0.9, 9, 1.8, 0.9);
            }
        }

        const double meio = BarraW / 2, yi = 23.5; // yi = centro da barra encostada embaixo
        switch (modelo)
        {
            case "inteira" or "inteira-redonda":
                Caixa(dc, barra, 0, 13, BarraW, 21);
                Caixa(dc, borda, 0, 13, BarraW, 0.8);
                Icones(meio - 32, yi, raio: modelo == "inteira" ? 2.5 : 5.5);
                Relogio(BarraW - 5, yi);
                break;
            case "esquerda" or "esquerda-brilho" or "esquerda-iniciar":
                Caixa(dc, barra, 0, 13, BarraW, 21);
                if (modelo == "esquerda-brilho")
                    dc.DrawRectangle(Faixa(new Point(0, 0), new Point(0, 1), (Cor("#90FFFFFF"), 0), (Cor("#20FFFFFF"), 1)), null, new Rect(0, 13, BarraW, 10));
                Caixa(dc, borda, 0, 13, BarraW, 0.8);
                if (modelo == "esquerda-iniciar")
                {
                    Caixa(dc, botao, 0, 13, 26, 21, 3);
                    for (int i = 0; i < 4; i++) Caixa(dc, P("#FFFFFFFF"), 9 + i % 2 * 4.4, 19.2 + i / 2 * 4.4, 3.6, 3.6, 0.6);
                    for (int i = 0; i < 2; i++)
                    {
                        Caixa(dc, uso, 31 + i * 30, 17, 28, 13, 2);
                        Caixa(dc, P(Apps[i]), 34 + i * 30, 20.5, 6, 6, 1.5);
                        Caixa(dc, texto, 43 + i * 30, 22.6, 12, 1.8, 0.9);
                    }
                }
                else Icones(5, yi);
                Relogio(BarraW - 5, yi);
                break;
            case "esquerda-nomes":
                Caixa(dc, barra, 0, 13, BarraW, 21);
                ComNomes(5, yi, 4, 2.5);
                Relogio(BarraW - 5, yi);
                break;
            case "juntos":
                Caixa(dc, barra, 0, 13, BarraW, 21);
                for (int i = 0; i < 7; i++)
                {
                    Caixa(dc, i == 2 ? uso : botao, 2 + i * 17, 15, 16, 17, 2);
                    Caixa(dc, P(Apps[i % Apps.Length]), 5 + i * 17, 18.5, 10, 10, 2);
                }
                if (cores[1] != cores[2]) Caixa(dc, P("#FFFFFFFF"), 36, 14, 16, 1.4);
                break;
            case "flutua" or "flutua-esquerda":
                Caixa(dc, barra, 6, 10, BarraW - 12, 19, modelo == "flutua" ? 8 : 4, borda, 0.8);
                Icones(modelo == "flutua" ? meio - 32 : 11, 19.5);
                Relogio(BarraW - 13, 19.5);
                break;
            case "caixas":
                Caixa(dc, barra, meio - 37, 10, 74, 18, 5, borda, 0.8);
                Icones(meio - 32, 19);
                Caixa(dc, barra, BarraW - 30, 10, 27, 18, 5, borda, 0.8);
                Relogio(BarraW - 6, 19);
                break;
            case "tres-caixas":
                Caixa(dc, barra, 3, 10, 27, 18, 4, borda, 0.8);
                dc.DrawEllipse(P("#FFF2B84B"), null, new Point(10, 19), 3, 3);
                Caixa(dc, texto, 16, 16.5, 10, 1.8, 0.9);
                Caixa(dc, texto, 16, 20.5, 7, 1.8, 0.9);
                goto case "caixas";
            case "juntas":
                Caixa(dc, barra, 14, 10, 74, 18, 5, borda, 0.8);
                Icones(19, 19);
                Caixa(dc, barra, 92, 10, 34, 18, 5, borda, 0.8);
                Relogio(121, 19);
                break;
            case "dock":
                Caixa(dc, barra, meio - 37, 13, 74, 15, 5, borda, 0.8);
                Icones(meio - 32, 20.5);
                break;
            case "soltos" or "soltos-esquerda" or "soltos-relogio":
                Caixa(dc, barra, 0, 11, BarraW, 23);
                Icones(modelo != "soltos-esquerda" ? meio - 38 : 4, 21, passo: 15.5, tam: 13.5, raio: modelo != "soltos-esquerda" ? 5 : 3);
                Caixa(dc, botao, BarraW - 31, 14.2, 28, 13.5, modelo != "soltos-esquerda" ? 5 : 3);
                Relogio(BarraW - 7, 21, modelo == "soltos-relogio" ? borda : null);
                break;
            case "soltos-nomes":
                ComNomes(8, 21, 4, 5.5);
                Caixa(dc, botao, BarraW - 31, 15.5, 28, 11, 5.5);
                Relogio(BarraW - 7, 21);
                break;
            case "fina":
                Caixa(dc, barra, 0, 25, BarraW, 9);
                for (int i = 0; i < 5; i++) Caixa(dc, P(Apps[i]), 84 + i * 7, 27.5, 4, 4, 1);
                Caixa(dc, texto, 122, 28.6, 14, 1.8, 0.9);
                break;
        }
    });

    /// <summary>Os formatos estão em VisuaisExtras.Iniciar. Os que são iguais aos dos visuais escolhidos usam o mesmo desenho.</summary>
    public static ImageSource IniciarExtra(string modelo, string[] cores, Color acento)
    {
        if (modelo == "tudo") return Iniciar(modelo, cores, acento);
        return Desenhar(W, H, dc =>
        {
            Brush painel = B(0), caixa = B(1), detalhe = B(2), borda = B(3);
            Brush B(int i) { var c = CorDe(cores[i], acento); return P(c, c.A); }
            if (modelo is not "tela") Barra(dc);

            void Painel(double x, double y, double w, double h, double raio = 5, bool busca = true)
            {
                Caixa(dc, painel, x, y, w, h, raio, borda, 0.8);
                if (busca) Caixa(dc, caixa, x + 4, y + 4.5, w - 8, 5, 2.5, cores[1] == "#00000000" ? detalhe : null, 0.5);
            }
            void Icones(double x, double y, int colunas, int linhas, double passoX = 9.6, double passoY = 9.5, double tam = 6, double raio = 1.6)
            {
                for (int l = 0; l < linhas; l++)
                    for (int c = 0; c < colunas; c++)
                        Caixa(dc, P(Apps[(l * 3 + c) % Apps.Length]), x + c * passoX, y + l * passoY, tam, tam, raio);
            }
            void Lista(double x, double y, int linhas, double largura, double passo = 6.5)
            {
                for (int i = 0; i < linhas; i++)
                {
                    Caixa(dc, P(Apps[(i * 2 + 1) % Apps.Length]), x, y + i * passo, 4, 4, 1);
                    Caixa(dc, detalhe, x + 6, y + i * passo + 1.2, largura - (i % 3 == 1 ? 4 : 0), 1.5, 0.7);
                }
            }
            void Rodape(double x, double y, double w)
            {
                dc.DrawEllipse(detalhe, null, new Point(x + 6, y), 1.7, 1.7);
                Caixa(dc, detalhe, x + w - 8, y - 1.3, 2.6, 2.6, 1.3);
            }
            // O celular da pessoa, que alguns visuais mostram do lado.
            void Celular(double x, double y, double w)
            {
                Caixa(dc, detalhe, x + w / 2 - 4, y, 8, 13, 1.6);
                Caixa(dc, painel, x + w / 2 - 3, y + 1.3, 6, 9.4, 0.8);
                for (int i = 0; i < 4; i++) Caixa(dc, detalhe, x + 3, y + 19 + i * 6, w - 6 - i % 2 * 4, 1.6, 0.8);
            }

            switch (modelo)
            {
                case "fixados":
                    Painel(28, 4, 56, 60);
                    Icones(34, 18, 5, 4);
                    Rodape(28, 60, 56);
                    break;
                case "moldura":
                    Caixa(dc, caixa, 22, 8, 68, 54, 8, borda, 0.8);
                    Caixa(dc, painel, 25, 11, 62, 40, 5);
                    Icones(31, 17, 5, 3, 11, 10.5);
                    Rodape(25, 56.5, 62);
                    break;
                case "colado":
                    Caixa(dc, painel, 22, 8, 68, 68, 5, borda, 0.8);
                    Caixa(dc, caixa, 27, 13, 58, 5, 2.5);
                    Icones(29, 24, 6, 4);
                    for (int i = 0; i < 5; i++) Caixa(dc, P(Apps[i]), 37.5 + i * 8, H - 7, 5, 5, 1.2);
                    break;
                case "lista-direita":
                    Painel(16, 4, 80, 60);
                    Icones(22, 17, 4, 2);
                    Lista(22, 39, 3, 14);
                    Caixa(dc, caixa, 63, 15, 0.8, 42);
                    Lista(68, 17, 6, 16);
                    Rodape(16, 61, 80);
                    break;
                case "lista-esquerda" or "lista-esquerda-fixados":
                    Painel(16, 4, 80, 60);
                    Lista(22, 17, 6, 14);
                    Caixa(dc, caixa, 46.5, 15, 0.8, 42);
                    Icones(52, 17, 4, modelo == "lista-esquerda" ? 2 : 4);
                    if (modelo == "lista-esquerda") Lista(52, 39, 3, 22);
                    Rodape(16, 61, 80);
                    break;
                case "blocos":
                    Caixa(dc, painel, 0, 3, 78, 64);
                    for (int i = 0; i < 4; i++) dc.DrawEllipse(detalhe, null, new Point(4, 44 + i * 6), 1.3, 1.3);
                    Lista(10, 8, 9, 12);
                    for (int l = 0; l < 4; l++)
                        for (int c = 0; c < 3; c++)
                        {
                            Caixa(dc, caixa, 36 + c * 13.5, 7 + l * 13.5, 12.5, 12.5);
                            Caixa(dc, P(Apps[(l * 3 + c) % Apps.Length]), 39.5 + c * 13.5, 10.5 + l * 13.5, 5.5, 5.5, 1);
                        }
                    break;
                case "quadro":
                    Painel(26, 4, 60, 60, 2);
                    for (int l = 0; l < 3; l++)
                        for (int c = 0; c < 4; c++)
                        {
                            Caixa(dc, caixa, 30.5 + c * 13, 16 + l * 13, 12, 12);
                            Caixa(dc, P(Apps[(l * 3 + c) % Apps.Length]), 33.5 + c * 13, 19 + l * 13, 6, 6, 1.2);
                        }
                    Rodape(26, 60, 60);
                    break;
                case "lista":
                    Caixa(dc, painel, 2, 3, 38, 62, 3, borda, 0.8);
                    Lista(8, 8, 8, 20);
                    Rodape(2, 61.5, 38);
                    break;
                case "categorias":
                    Painel(24, 4, 64, 60);
                    if (cores[2] == "acento-vivo") { Caixa(dc, detalhe, 28, 13.2, 56, 1.1); detalhe = P("#A0FFFFFF"); }
                    Icones(30, 18, 6, 1);
                    for (int i = 0; i < 6; i++)
                    {
                        double x = 29.5 + i % 3 * 18.5, y = 28 + i / 3 * 15.5;
                        Caixa(dc, caixa, x, y, 16, 13.5, 2.5);
                        for (int j = 0; j < 4; j++) Caixa(dc, P(Apps[(i + j * 2) % Apps.Length]), x + 3 + j % 2 * 6, y + 2 + j / 2 * 5.2, 4, 4, 1);
                    }
                    Rodape(24, 61.2, 64);
                    break;
                case "celular":
                    Painel(12, 4, 88, 60, busca: false);
                    Caixa(dc, caixa, 16, 8.5, 54, 5, 2.5);
                    Icones(19, 18, 5, 2);
                    Lista(19, 40, 3, 14);
                    Lista(44, 40, 3, 14);
                    Caixa(dc, caixa, 73, 8, 23, 52, 3);
                    Celular(73, 11, 23);
                    Rodape(12, 61, 60);
                    break;
                case "separado":
                    Caixa(dc, painel, 14, 4, 50, 25, 4, borda, 0.8);
                    Caixa(dc, caixa, 18, 8, 42, 4.5, 2.2);
                    Icones(19, 17, 4, 1, 11);
                    for (int i = 0; i < 4; i++)
                    {
                        double x = 14 + i % 2 * 26, y = 32 + i / 2 * 16;
                        Caixa(dc, painel, x, y, 24, 14, 4, borda, 0.8);
                        Icones(x + 3.5, y + 4, 3, 1, 6.2, tam: 5);
                    }
                    Caixa(dc, painel, 68, 4, 28, 58, 4, borda, 0.8);
                    Celular(68, 9, 28);
                    break;
                case "largo":
                    Caixa(dc, painel, 6, 10, 100, 54, 4);
                    Icones(13, 16, 9, 2, 10);
                    Lista(13, 39, 4, 24, 5.5);
                    Lista(60, 39, 4, 24, 5.5);
                    break;
                case "tela":
                    Caixa(dc, painel, 0, 0, W, H);
                    Caixa(dc, caixa, 26, 6, 60, 5.5, 2.7);
                    Icones(14, 17, 8, 3, 11.2, 11);
                    for (int i = 0; i < 4; i++) Caixa(dc, caixa, 13 + i * 22.5, 51, 19, 12, 2.5);
                    Barra(dc);
                    break;
                case "busca-pequena":
                    Caixa(dc, painel, 31, 51, 50, 11, 4, borda, 0.8);
                    dc.DrawEllipse(null, new Pen(detalhe, 1.1), new Point(38, 56), 1.7, 1.7);
                    dc.DrawLine(new Pen(detalhe, 1.1), new Point(39.3, 57.3), new Point(40.8, 58.8));
                    Caixa(dc, caixa, 45, 55.4, 28, 2, 1);
                    break;
                case "comandos":
                    Caixa(dc, painel, 16, 8, 80, 52, 5, borda, 0.8);
                    Caixa(dc, detalhe, 22, 13, 30, 1.8, 0.9);
                    dc.DrawRectangle(Faixa(new Point(0, 0), new Point(1, 0), (Cor("#FF5A6CF0"), 0), (Cor("#FFE0607A"), 1)), null, new Rect(16, 19, 80, 1));
                    Caixa(dc, P("#28FFFFFF"), 19, 23, 74, 7.5, 2);
                    Lista(22, 25, 5, 30);
                    break;
            }
        });
    }
}
