using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Aurora.Core;
using Microsoft.Win32;
using WinCursor = System.Windows.Input.Cursor;
using WinCursors = System.Windows.Input.Cursors;

namespace Aurora;

/// <summary>Um item das listas de visual do Windhawk.</summary>
public sealed record ThemeItem(string Key, string Label)
{
    public override string ToString() => Label;

    /// <summary>O grupo da lista e a miniatura: na barra, quatro cores (barra, botão, botão em uso e borda) ou um desenho; no Iniciar, sempre um desenho.</summary>
    public string Grupo { get; init; } = "";
    public string[]? Cores { get; init; }
    public ImageSource? Mini { get; init; }
    public string Titulo => Label.Split("  ·  ")[0];
    public string Detalhe => Label.Split("  ·  ") is { Length: > 1 } p ? p[1] : "";
}

public partial class MainWindow : Window
{
    Snapshot _snapshot = null!;
    Color _accent;
    Preset _preset = Presets.All[0];
    (string Estilo, string Fundo)? _altTabPendente;   // do visual pronto: grava no Aplicar
    string? _imagem;
    List<string> _pastas = [];
    Color _corPasta = IconMaker.Colors[0].Color;
    bool _ignorarCorLivre;
    readonly WindhawkPreview _previa = new();
    string _aplicadoBarra = "", _aplicadoIniciar = "";

    const string GrupoAurora = "Da Aurora", GrupoJogos = "Inspiradas em jogos", GrupoOutros = "Outros estilos", GrupoResto = "Todas as outras da extensão", GrupoTodosIniciar = "Todos os outros da extensão";

    /// <summary>
    /// Visuais da barra escolhidos a dedo entre os da extensão: um de cada estilo, sem os quase iguais.
    /// Ficaram de fora também os que escondem o botão Iniciar. Os outros só aparecem com "Mostrar todos". Cores = miniatura (barra, botão, botão em uso e borda).
    /// </summary>
    static readonly (string Key, string Nome, string Detalhe, string[] Cores)[] EscolhidosBarra =
    [
        ("SimplyTransparent", "Transparente", "Sem fundo nenhum: só os ícones sobre o papel de parede", ["#10FFFFFF", "#00FFFFFF", "#40FFFFFF", "#18FFFFFF"]),
        ("OS26_Liquid_Glass_variant_ClearMacDock", "Dock de vidro claro", "Ícones numa base de vidro que flutua no meio", ["#60FFFFFF", "#30FFFFFF", "#80FFFFFF", "#A0FFFFFF"]),
        ("OS26_Liquid_Glass_variant_DarkMacDock", "Dock de vidro com botões pretos", "Igual ao de cima, com os botões pretos e o relógio em vermelho", ["#60FFFFFF", "#FF101014", "#FF2E2E36", "#90FFFFFF"]),
        ("LiquidGlass2", "Vidro líquido", "Ícones e relógio em duas cápsulas de vidro (sem o botão do volume)", ["#50DCEBFF", "#20FFFFFF", "#60FFFFFF", "#A0FFFFFF"]),
        ("Matter", "Quadradinhos", "Cada ícone num quadradinho escuro, sem fundo na barra", ["#00000000", "#E01A1F26", "#FF000000", "#00000000"]),
        ("Bubbles", "Bolhas", "Barra preta com cada ícone dentro de um círculo", ["#F0181818", "#FF3A3A40", "#FF6B93C8", "#F0181818"]),
        ("One_UI_8_5_variant_Dock", "Celular", "Ícones grandes e redondos, como na tela de um celular", ["#30FFFFFF", "#FFE9ECF4", "#FF5B8DEF", "#30FFFFFF"]),
        ("WinXP", "Windows XP", "Azul com o botão Iniciar verde", ["#FF245EDC", "#FF3C81F0", "#FF3A9B35", "#FF4E93F5"]),
        ("Windows7", "Windows 7", "Vidro com brilho, como no Windows 7", ["#A0506A80", "#50FFFFFF", "#B0D8F0FF", "#80C8DCEC"]),
    ];
    /// <summary>Saiu da lista: a Aurora tem a dela (Blocos), mais moderna e sem baixar imagens da internet.</summary>
    const string MinecraftAntigo = "Minecraft_Hotbar";

    /// <summary>Visuais do Iniciar escolhidos a dedo (a lista mostra só estes, com nomes simples). Modelo e Cores = miniatura.</summary>
    static readonly (string Key, string Nome, string Detalhe, string Modelo, string[] Cores)[] EscolhidosIniciar =
    [
        ("OnlySearch", "Só a busca", "Uma barra de pesquisa e nada mais", "busca", ["#F02B2B30", "#FF3D3D44", "#E0FFFFFF", "#40FFFFFF"]),
        ("RosePine", "Rosé", "Escuro com detalhes rosa e ícones grandes", "redondo", ["#FF191724", "#FF2C2942", "#FFEB6F92", "#FFEBBCBA"]),
        ("Everblush", "Verde suave", "Escuro esverdeado, com tudo à mostra", "tudo", ["#FF141B1E", "#FF2D373B", "#FF8CCF7E", "#508CCF7E"]),
        ("OS26 Tahoe App Launcher_variant_DarkCenter", "Lançador escuro", "Ícones grandes no meio da tela", "lancador", ["#B0101014", "#50FFFFFF", "#FFFFFFFF", "#40FFFFFF"]),
        ("OS26 Tahoe App Launcher_variant_ClearCenter", "Lançador de vidro", "Ícones grandes no meio, vidro claro", "lancador", ["#58FFFFFF", "#70FFFFFF", "#FFFFFFFF", "#90FFFFFF"]),
        ("OS26 Tahoe App Launcher_variant_DarkBottom", "Lançador escuro embaixo", "Ícones grandes, perto da barra", "lancador-embaixo", ["#B0101014", "#50FFFFFF", "#FFFFFFFF", "#40FFFFFF"]),
        ("OS26 Tahoe App Launcher_variant_ClearBottom", "Lançador de vidro embaixo", "Ícones grandes, vidro claro, perto da barra", "lancador-embaixo", ["#58FFFFFF", "#70FFFFFF", "#FFFFFFFF", "#90FFFFFF"]),
    ];

    public MainWindow()
    {
        InitializeComponent();
        PresetList.ItemsSource = Presets.All;
        AccentList.ItemsSource = Presets.Accents;
        // A prévia acompanha qualquer mudança dessas opções.
        foreach (var t in new System.Windows.Controls.Primitives.ToggleButton[]
                 { RbClaro, RbEscuro, ChkTransparencia, ChkCorNaBarra, RbPapelManter, RbPapelDegrade, RbPapelImagem, RbCentro, RbEsquerda })
        {
            t.Checked += (_, _) => PedirPrevia();
            t.Unchecked += (_, _) => PedirPrevia();
        }
        Loaded += (_, _) =>
        {
            // Primeira coisa: guardar como o Windows está (cada configuração só na primeira vez).
            _snapshot = Snapshot.EnsureCaptured();
            CarregarTudo();
            IlustrarOpcoes(); // antes do menu: "Procurar uma opção" usa os nomes
            MontarMenu();
            Dispatcher.BeginInvoke(() => Rolagem.ScrollToTop(), System.Windows.Threading.DispatcherPriority.ApplicationIdle);
            Status($"Tudo pronto. O jeito original do seu Windows está guardado desde {_snapshot.Created:dd/MM/yyyy HH:mm}.");
            IniciarVersao();
            if (Limpeza.SetaComDefeito) Dispatcher.BeginInvoke(ConsertarSeta, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        };
    }

    void CarregarTudo()
    {
        LoadForm(SystemSettings.Read());
        RbPapelManter.IsChecked = true;
        CarregarWindhawk();
        CarregarCursores();
        CarregarMeusVisuais();
        CarregarIcones();
        CarregarAltTab();
        CarregarPapelAnimado();
        CarregarTemaAuto();
        CarregarBusca();
    }

    // ------------------------------------------------------------------ Busca rápida

    bool _carregandoBusca;

    void CarregarBusca()
    {
        _carregandoBusca = true;
        ChkBusca.IsChecked = BuscaRapida.Enabled;
        ChkBusca.IsEnabled = BtnVerBusca.IsEnabled = Ajudante.Available;
        TxtBusca.Text = !Ajudante.Available ? "O ajudante (AuroraAjudante.exe) não está na pasta da Aurora."
            : BuscaRapida.Enabled ? (BuscaRapida.Erro ?? "Ligada: aperte Alt+Espaço para abrir. Também liga sozinha quando o Windows abre.")
            : "Desligada.";
        _carregandoBusca = false;
    }

    async void Busca_Ligar(object sender, RoutedEventArgs e)
    {
        if (_carregandoBusca) return;
        var p = BuscaRapida.Set(true);
        Status(p == null ? "Busca rápida ligada: aperte Alt+Espaço." : "Não deu para ligar: " + p);
        await Task.Delay(1500); // o ajudante conta se conseguiu o atalho
        CarregarBusca();
    }

    void Busca_Desligar(object sender, RoutedEventArgs e)
    {
        if (_carregandoBusca) return;
        var p = BuscaRapida.Set(false);
        Status(p == null ? "Busca rápida desligada." : "Não deu para desligar: " + p);
        CarregarBusca();
    }

    void VerBusca_Click(object sender, RoutedEventArgs e) => BuscaRapida.Demo();

    // ------------------------------------------------------------------ Claro de dia, escuro de noite

    bool _carregandoTema;

    void CarregarTemaAuto()
    {
        _carregandoTema = true;
        if (CmbClaroAs.Items.Count == 0)
        {
            var horas = Enumerable.Range(0, 48).Select(i => $"{i / 2:00}:{(i % 2) * 30:00}").ToList();
            CmbClaroAs.ItemsSource = horas;
            CmbEscuroAs.ItemsSource = horas;
        }
        CmbClaroAs.SelectedItem = TemaAuto.ClaroAs;
        CmbEscuroAs.SelectedItem = TemaAuto.EscuroAs;
        bool on = TemaAuto.Enabled;
        ChkTemaAuto.IsChecked = on;
        ChkTemaAuto.IsEnabled = Ajudante.Available;
        PainelTemaAuto.IsEnabled = on;
        PainelTemaAuto.Opacity = on ? 1 : 0.5;
        RbClaro.IsEnabled = RbEscuro.IsEnabled = !on;
        if (on) (TemaAuto.EhDiaAgora ? RbClaro : RbEscuro).IsChecked = true;
        string Nome(string p) => p == "" ? "a de sempre" : System.IO.Path.GetFileName(p);
        TxtTemaAuto.Text = !on ? "Desligado: o tema fica o que você escolher acima."
            : $"Agora é {(TemaAuto.EhDiaAgora ? "dia: tema claro" : "noite: tema escuro")}. Imagem do dia: {Nome(TemaAuto.PapelDia)}; da noite: {Nome(TemaAuto.PapelNoite)}.";
        _carregandoTema = false;
    }

    void TemaAuto_Ligar(object sender, RoutedEventArgs e)
    {
        if (_carregandoTema) return;
        var p = TemaAuto.Set(true);
        Status(p == null ? "Pronto: o tema agora troca sozinho nos horários escolhidos." : "Não deu para ligar: " + p);
        CarregarTemaAuto();
    }

    void TemaAuto_Desligar(object sender, RoutedEventArgs e)
    {
        if (_carregandoTema) return;
        var p = TemaAuto.Set(false);
        Status(p == null ? "Troca automática desligada: o tema fica o que você escolher." : "Não deu para desligar: " + p);
        CarregarTemaAuto();
    }

    void HorarioTema_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_carregandoTema || sender is not ComboBox { SelectedItem: string hora } cb) return;
        if (cb == CmbClaroAs) TemaAuto.ClaroAs = hora; else TemaAuto.EscuroAs = hora;
        Status($"Claro às {TemaAuto.ClaroAs}, escuro às {TemaAuto.EscuroAs}.");
        CarregarTemaAuto();
    }

    string? EscolherFoto(string titulo)
    {
        var dlg = new OpenFileDialog { Title = titulo, Filter = "Imagens|*.jpg;*.jpeg;*.png;*.bmp" };
        return dlg.ShowDialog(this) == true ? dlg.FileName : null;
    }

    void PapelDia_Click(object sender, RoutedEventArgs e)
    {
        if (EscolherFoto("Imagem de fundo para o dia") is { } f) { TemaAuto.PapelDia = f; CarregarTemaAuto(); }
    }

    void PapelNoite_Click(object sender, RoutedEventArgs e)
    {
        if (EscolherFoto("Imagem de fundo para a noite") is { } f) { TemaAuto.PapelNoite = f; CarregarTemaAuto(); }
    }

    void SemPapeisTema_Click(object sender, RoutedEventArgs e)
    {
        TemaAuto.PapelDia = ""; TemaAuto.PapelNoite = "";
        CarregarTemaAuto();
    }

    // ------------------------------------------------------------------ Papel de parede animado

    bool _carregandoPapel;

    void CarregarPapelAnimado()
    {
        _carregandoPapel = true;
        ChkPapelAnimado.IsChecked = PapelAnimado.Enabled;
        ChkPapelAnimado.IsEnabled = Ajudante.Available;
        var vel = PapelAnimado.Speed;
        RbVelCalma.IsChecked = vel == "Calma";
        RbVelNormal.IsChecked = vel == "Normal";
        RbVelViva.IsChecked = vel == "Viva";
        TxtPapelAnimado.Text = !Ajudante.Available ? "O ajudante (AuroraAjudante.exe) não está na pasta da Aurora."
            : PapelAnimado.Enabled ? "Ligado. Também liga sozinho quando o Windows abre." : "Desligado: fica a imagem normal.";
        _carregandoPapel = false;
    }

    void PapelAnimado_Ligar(object sender, RoutedEventArgs e)
    {
        if (_carregandoPapel) return;
        var problema = PapelAnimado.Set(true);
        Status(problema == null ? "Aurora animada ligada. Minimize as janelas para ver o papel de parede." : "Não deu para ligar: " + problema);
        CarregarPapelAnimado();
    }

    void PapelAnimado_Desligar(object sender, RoutedEventArgs e)
    {
        if (_carregandoPapel) return;
        var problema = PapelAnimado.Set(false);
        Status(problema == null ? "Aurora animada desligada: voltou a imagem normal." : "Não deu para desligar: " + problema);
        CarregarPapelAnimado();
    }

    void VelPapel_Checked(object sender, RoutedEventArgs e)
    {
        if (_carregandoPapel || sender is not RadioButton { Tag: string vel }) return;
        PapelAnimado.Speed = vel;
        Status($"Velocidade da aurora: {vel}.");
    }

    // ------------------------------------------------------------------ Alt+Tab

    bool _carregandoAltTab;

    void CarregarAltTab()
    {
        _carregandoAltTab = true;
        if (PainelEstilos.Children.Count == 0)
        {
            var nomes = new Dictionary<string, (string Nome, string Texto)>
            {
                ["Fileira"] = ("Fileira", "Uma do lado da outra, a escolhida grande no meio"),
                ["Carrossel"] = ("Carrossel", "Giram em roda, como um carrossel"),
                ["Pilha"] = ("Pilha 3D", "Empilhadas em profundidade, uma atrás da outra"),
                ["Grade"] = ("Grade", "Todas de uma vez, lado a lado"),
                ["Arco"] = ("Arco", "Em curva, como cartas na mão"),
                ["Roda"] = ("Roda gigante", "Giram de cima para baixo"),
                ["Icones"] = ("Só ícones", "Só os ícones dos programas: o mais leve e rápido"),
                ["Destaque"] = ("Destaque", "A escolhida bem grande e as outras numa lista ao lado"),
                ["Circulo"] = ("Círculo", "Em roda, com o mouse no meio: aponte para escolher"),
                ["CirculoCentro"] = ("Círculo central", "Em roda, e a escolhida vai para o meio, bem grande"),
            };
            foreach (var estilo in AltTab.Styles)
            {
                var (nome, texto) = nomes[estilo];
                var conteudo = new StackPanel { Margin = new Thickness(0, 4, 0, 0) };
                conteudo.Children.Add(new Viewbox { Child = PreviaAltTab(estilo), StretchDirection = StretchDirection.DownOnly, HorizontalAlignment = HorizontalAlignment.Left });
                conteudo.Children.Add(new TextBlock { Text = nome, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 8, 0, 0) });
                conteudo.Children.Add(new TextBlock { Text = texto, FontSize = 12, Opacity = 0.65, TextWrapping = TextWrapping.Wrap });
                var rb = new RadioButton { GroupName = "EstiloAltTab", Tag = estilo, Content = conteudo,
                    Margin = new Thickness(0, 0, 10, 14), VerticalContentAlignment = VerticalAlignment.Top,
                    VerticalAlignment = VerticalAlignment.Top };
                System.Windows.Automation.AutomationProperties.SetName(rb, nome);
                rb.Checked += EstiloAltTab_Checked;
                PainelEstilos.Children.Add(rb);
            }
        }
        var atual = AltTab.Style;
        foreach (RadioButton rb in PainelEstilos.Children) rb.IsChecked = (string)rb.Tag == atual;
        if (PainelFundos.Children.Count == 0)
            foreach (var (key, nome) in AltTab.Fundos)
            {
                var rb = new RadioButton { GroupName = "FundoAltTab", Tag = key, Content = nome, Margin = new Thickness(0, 0, 20, 10) };
                Ilustrar(rb, Miniaturas.FundoAltTab(key, _accent));
                rb.Checked += FundoAltTab_Checked;
                PainelFundos.Children.Add(rb);
            }
        var fundo = AltTab.Fundo;
        foreach (RadioButton rb in PainelFundos.Children) rb.IsChecked = (string)rb.Tag == fundo;
        ChkAltTab.IsChecked = AltTab.Enabled;
        bool tem = AltTab.Available;
        ChkAltTab.IsEnabled = BtnVerAltTab.IsEnabled = tem;
        TxtAltTab.Text = !tem ? "O ajudante (AuroraAjudante.exe) não está na pasta da Aurora."
            : AltTab.Enabled ? (AltTab.Running ? "Ligado. Também abre sozinho quando o Windows liga." : "Ligado, mas o ajudante não está aberto agora.")
            : "Desligado: o Alt+Tab é o normal do Windows.";
        _carregandoAltTab = false;
    }

    /// <summary>Desenho pequeno de como cada estilo arruma as janelas.</summary>
    static Border PreviaAltTab(string estilo)
    {
        (double x, double y, double w, double h, double op, bool sel)[] r = estilo switch
        {
            "Carrossel" => [(62, 14, 36, 22, .35, false), (14, 32, 40, 26, .6, false), (106, 32, 40, 26, .6, false), (50, 40, 60, 38, 1, true)],
            "Pilha" => [(84, 10, 48, 30, .3, false), (70, 17, 54, 34, .45, false), (56, 24, 60, 38, .65, false), (36, 34, 70, 46, 1, true)],
            "Grade" => [(14, 20, 40, 25, .75, false), (60, 20, 40, 25, .75, false), (106, 20, 40, 25, 1, true),
                        (14, 52, 40, 25, .75, false), (60, 52, 40, 25, .75, false)],
            "Arco" => [(6, 52, 30, 20, .35, false), (124, 52, 30, 20, .35, false), (26, 34, 38, 26, .65, false), (96, 34, 38, 26, .65, false), (50, 16, 60, 40, 1, true)],
            "Roda" => [(56, 6, 48, 22, .4, false), (56, 64, 48, 22, .4, false), (38, 24, 84, 44, 1, true)],
            "Icones" => [(18, 28, 124, 36, .5, false), (26, 34, 24, 24, .9, false), (56, 34, 24, 24, .9, false), (86, 32, 28, 28, 1, true), (116, 34, 20, 24, .9, false)],
            "Destaque" => [(10, 16, 96, 60, 1, true), (114, 8, 38, 22, .7, false), (114, 35, 38, 22, .7, false), (114, 62, 38, 22, .7, false)],
            _ => [(6, 38, 26, 18, .35, false), (128, 38, 26, 18, .35, false), (24, 32, 38, 26, .65, false), (98, 32, 38, 26, .65, false), (46, 22, 68, 44, 1, true)],
        };
        var canvas = new System.Windows.Controls.Canvas { Width = 160, Height = 92 };
        if (estilo.StartsWith("Circulo"))
        {
            // Anel com gomos e o gomo de baixo na cor de destaque.
            var cor = (Brush)Application.Current.FindResource(SystemColors.AccentColorBrushKey);
            var anel = new System.Windows.Shapes.Ellipse { Width = 84, Height = 84, Stroke = new SolidColorBrush(Color.FromRgb(0x2C, 0x2E, 0x38)), StrokeThickness = 22 };
            System.Windows.Controls.Canvas.SetLeft(anel, 38); System.Windows.Controls.Canvas.SetTop(anel, 4);
            canvas.Children.Add(anel);
            var arco = new System.Windows.Shapes.Path
            {
                Stroke = cor, StrokeThickness = 22,
                Data = Geometry.Parse("M 59.4,66.6 A 31,31 0 0 0 100.6,66.6"),
            };
            canvas.Children.Add(arco);
            bool centro = estilo == "CirculoCentro";
            (double x, double y, double w, double h, bool sel)[] cartoes = centro
                ? [(72, 8, 16, 11, false), (43, 40, 16, 11, false), (101, 40, 16, 11, false), (66, 37, 28, 18, true)]
                : [(71, 9, 18, 12, false), (42, 40, 18, 12, false), (100, 40, 18, 12, false), (68, 68, 24, 16, true)];
            foreach (var (x, y, w, h, sel) in cartoes)
            {
                var c = new System.Windows.Shapes.Rectangle
                {
                    Width = w, Height = h, RadiusX = 2, RadiusY = 2,
                    Fill = new SolidColorBrush(Color.FromRgb(0x4A, 0x4D, 0x5A)),
                    Stroke = sel ? Brushes.White : new SolidColorBrush(Color.FromArgb(70, 255, 255, 255)), StrokeThickness = sel ? 1.5 : 1,
                };
                System.Windows.Controls.Canvas.SetLeft(c, x); System.Windows.Controls.Canvas.SetTop(c, y);
                canvas.Children.Add(c);
            }
            if (!centro)
            {
                var mouse = new System.Windows.Shapes.Path
                {
                    Fill = Brushes.White, Stroke = Brushes.Black, StrokeThickness = 0.8,
                    Data = Geometry.Parse("M 80,40 L 80,52 L 83,49 L 85.5,54 L 87.5,53 L 85,48 L 89,48 Z"),
                };
                canvas.Children.Add(mouse);
            }
            return new Border { Background = new SolidColorBrush(Color.FromRgb(0x14, 0x15, 0x1A)), CornerRadius = new CornerRadius(8),
                Child = canvas, HorizontalAlignment = HorizontalAlignment.Left };
        }
        if (estilo == "Carrossel")
        {
            var anel = new System.Windows.Shapes.Ellipse { Width = 128, Height = 46, Stroke = new SolidColorBrush(Color.FromArgb(50, 255, 255, 255)), StrokeThickness = 1 };
            System.Windows.Controls.Canvas.SetLeft(anel, 16); System.Windows.Controls.Canvas.SetTop(anel, 28);
            canvas.Children.Add(anel);
        }
        var destaque = (Brush)Application.Current.FindResource(SystemColors.AccentColorBrushKey);
        foreach (var (x, y, w, h, op, sel) in r)
        {
            var ret = new System.Windows.Shapes.Rectangle
            {
                Width = w, Height = h, RadiusX = 4, RadiusY = 4, Opacity = op,
                Fill = new SolidColorBrush(Color.FromRgb(0x3A, 0x3D, 0x48)),
                Stroke = sel ? destaque : new SolidColorBrush(Color.FromArgb(70, 255, 255, 255)),
                StrokeThickness = sel ? 2 : 1,
            };
            System.Windows.Controls.Canvas.SetLeft(ret, x); System.Windows.Controls.Canvas.SetTop(ret, y);
            canvas.Children.Add(ret);
        }
        return new Border { Background = new SolidColorBrush(Color.FromRgb(0x14, 0x15, 0x1A)), CornerRadius = new CornerRadius(8),
            Child = canvas, HorizontalAlignment = HorizontalAlignment.Left };
    }

    void FundoAltTab_Checked(object sender, RoutedEventArgs e)
    {
        if (_carregandoAltTab || sender is not RadioButton { Tag: string fundo } rb) return;
        var nome = System.Windows.Automation.AutomationProperties.GetName(rb);
        AltTab.Fundo = fundo;
        Status($"Fundo do Alt+Tab: {nome}. Já vale na próxima vez que você apertar Alt+Tab.");
    }

    void EstiloAltTab_Checked(object sender, RoutedEventArgs e)
    {
        if (_carregandoAltTab || sender is not RadioButton { Tag: string estilo }) return;
        AltTab.Style = estilo;
        Status($"Estilo do Alt+Tab: {estilo}. Já vale na próxima vez que você apertar Alt+Tab.");
    }

    void AltTab_Ligar(object sender, RoutedEventArgs e)
    {
        if (_carregandoAltTab) return;
        try { AltTab.Enable(); Status("Alt+Tab da Aurora ligado. Segure Alt e aperte Tab para ver."); }
        catch (Exception ex) { Status("Não deu para ligar o Alt+Tab: " + ex.Message); }
        CarregarAltTab();
    }

    void AltTab_Desligar(object sender, RoutedEventArgs e)
    {
        if (_carregandoAltTab) return;
        var problema = AltTab.Disable();
        Status(problema == null ? "Alt+Tab da Aurora desligado: voltou o normal do Windows." : "Não deu para desligar: " + problema);
        CarregarAltTab();
    }

    void VerAltTab_Click(object sender, RoutedEventArgs e) => AltTab.Demo(AltTab.Style);

    // ------------------------------------------------------------------ Visual, barra e Iniciar

    void LoadForm(VisualSettings s)
    {
        (s.Dark ? RbEscuro : RbClaro).IsChecked = true;
        SelectAccent(s.Accent);
        ChkTransparencia.IsChecked = s.Transparency;
        ChkSombras.IsChecked = s.Shadows;
        ChkCorNaBarra.IsChecked = s.AccentOnTaskbar;
        (s.IconsLeft ? RbEsquerda : RbCentro).IsChecked = true;
        ChkPesquisa.IsChecked = s.ShowSearch;
        ChkVisao.IsChecked = s.ShowTaskView;
        ChkWidgets.IsChecked = s.ShowWidgets;
        (s.StartLayout switch { 1 => RbIniciarFixados, 2 => RbIniciarRecomendados, _ => RbIniciarPadrao }).IsChecked = true;
        ChkIniciarApps.IsChecked = s.StartRecentApps;
        ChkIniciarArquivos.IsChecked = s.StartRecentFiles;
        ChkIniciarDicas.IsChecked = s.StartTips;
        ChkSemSeta.IsChecked = Limpeza.SemSeta;
        ChkMenuCompleto.IsChecked = Limpeza.MenuCompleto;
        ChkEsconderIcones.IsChecked = Limpeza.IconesEscondidos;
    }

    void CarregarWindhawk()
    {
        CartaoInstalar.Visibility = WindhawkInstaller.Missing ? Visibility.Visible : Visibility.Collapsed;
        if (WindhawkInstaller.SoDesligado)
        {
            TxtInstalarTitulo.Text = "O Windhawk está desligado";
            TxtInstalarExplica.Text = "Tudo já está instalado, mas o Windhawk (o programa que redesenha a barra e o Iniciar) não está ligado, então a barra e o Iniciar ficam no visual normal. Clique para ligar de novo; ele também volta a ligar sozinho com o Windows. O Windows vai pedir permissão.";
            BtnInstalar.Content = "Ligar o Windhawk";
        }
        else
        {
            TxtInstalarTitulo.Text = "Falta uma peça para mudar a barra e o Iniciar";
            TxtInstalarExplica.Text = "Para redesenhar a barra e o Iniciar, a Aurora usa o Windhawk: um programa gratuito e de código aberto, usado por milhões de pessoas, que entra no Explorador do Windows para trocar o desenho. A Aurora instala ele e as 2 extensões (Taskbar Styler e Start Menu Styler) direto das fontes oficiais. O Windows vai pedir permissão uma vez.";
            BtnInstalar.Content = "Instalar com 1 clique";
        }
        CarregarBarras();
        CarregarIniciar();
    }

    void TodosBarra_Click(object sender, RoutedEventArgs e) => CarregarBarras((CmbBarra.SelectedItem as ThemeItem)?.Key);

    /// <summary>A lista da barra: em grupos, com miniatura. Sem "Mostrar todos", só as da Aurora e as escolhidas.
    /// escolhida = o que já estava marcado no painel ("Mostrar todos" não pode perder a escolha).</summary>
    void CarregarBarras(string? escolhida = null)
    {
        var pronto = Windhawk.IsInstalled && Windhawk.ModInstalled(Windhawk.TaskbarMod);
        var itens = new List<ThemeItem>
        {
            ExtraBarra("", "Normal do Windows", "Do Windows"),
        };
        var temas = pronto ? Windhawk.ListThemes(Windhawk.TaskbarMod).Where(t => t.Key != "").ToList() : [];
        if (pronto)
        {
            itens.AddRange(AuroraThemes.List(Windhawk.TaskbarMod).OrderBy(t => t.Jogo != null)
                .Select(t => new ThemeItem(t.Key, $"{t.Nome}  ·  {t.Descricao}") { Grupo = t.Jogo == null ? GrupoAurora : GrupoJogos, Cores = t.Cores }));
            itens.AddRange(EscolhidosBarra.Where(e => temas.Any(t => t.Key == e.Key))
                .Select(e => new ThemeItem(e.Key, $"{e.Nome}  ·  {e.Detalhe}") { Grupo = GrupoOutros, Cores = e.Cores }));
            if (ChkTodosBarra.IsChecked == true)
                itens.AddRange(temas.Where(t => t.Key != MinecraftAntigo && !itens.Any(i => i.Key == t.Key))
                    .Select(t => ExtraBarra(t.Key, t.Label, GrupoResto)));
        }
        // O visual ligado agora aparece sempre, mesmo que tenha saído da lista.
        var atual = pronto ? Windhawk.CurrentTheme(Windhawk.TaskbarMod) ?? "" : "";
        foreach (var key in new[] { atual, escolhida ?? "" })
            if (!itens.Any(i => i.Key == key))
                itens.Add(ExtraBarra(key, temas.FirstOrDefault(t => t.Key == key)?.Label ?? key, "Escolhida agora"));

        CmbBarra.IsEnabled = ChkTodosBarra.IsEnabled = pronto;
        CmbBarra.ItemsSource = itens;
        var vista = System.Windows.Data.CollectionViewSource.GetDefaultView(itens);
        vista.GroupDescriptions.Clear();
        vista.GroupDescriptions.Add(new System.Windows.Data.PropertyGroupDescription(nameof(ThemeItem.Grupo)));
        CmbBarra.SelectedItem = itens.First(i => i.Key == (escolhida ?? atual));
        CmbBarra.ScrollIntoView(CmbBarra.SelectedItem);
        TxtBarra.Text = !pronto
            ? "Falta instalar o Windhawk e a extensão \"Windows 11 Taskbar Styler\": use o botão \"Instalar com 1 clique\" lá em cima."
            : (Windhawk.ModEnabled(Windhawk.TaskbarMod) ? "" : "A extensão está desligada no Windhawk. ") +
              "A miniatura é só um desenho. Use \"Testar ao vivo\" para ver cada uma na barra de verdade. Se travar, reinicie o PC ou use Desfazer tudo.";
    }

    ThemeItem ExtraBarra(string key, string nome, string grupo)
    {
        if (!VisuaisExtras.Barra.TryGetValue(key, out var x)) return new(key, nome) { Grupo = grupo };
        string[] normal = RbEscuro.IsChecked == true
            ? ["#F01C1C20", "#00FFFFFF", "#30FFFFFF", "#28FFFFFF"] : ["#F0EEF0F5", "#00000000", "#24000000", "#20000000"];
        return new(key, x.Detalhe == "" ? nome : $"{nome}  ·  {x.Detalhe}") { Grupo = grupo, Mini = Miniaturas.BarraExtra(x.Modelo, x.Cores.Length == 4 ? x.Cores : normal, _accent) };
    }

    ThemeItem ExtraIniciar(string key, string nome, string grupo, string[] normal) => VisuaisExtras.Iniciar.TryGetValue(key, out var x)
        ? new(key, $"{nome}  ·  {x.Detalhe}") { Grupo = grupo, Mini = Miniaturas.IniciarExtra(x.Modelo, x.Cores.Length == 4 ? x.Cores : normal, _accent) }
        : new(key, nome) { Grupo = grupo };

    void TodosIniciar_Click(object sender, RoutedEventArgs e)
    {
        if (IsLoaded) CarregarIniciar((CmbIniciar.SelectedItem as ThemeItem)?.Key); // mantém o que estava escolhido
    }

    async void Instalar_Click(object sender, RoutedEventArgs e)
    {
        BtnInstalar.IsEnabled = false;
        TxtInstalar.Text = "Instalando... pode levar alguns minutos. Deixe a Aurora aberta.";
        Status("Instalando o Windhawk e as extensões...");
        var code = await WindhawkInstaller.RequestAsync();
        BtnInstalar.IsEnabled = true;
        if (code == -1)
        {
            TxtInstalar.Text = "Você disse \"Não\" na permissão do Windows. Nada foi instalado.";
            Status("Instalação cancelada.");
            return;
        }
        CarregarWindhawk();
        if (code == 0 && !WindhawkInstaller.Missing)
        {
            TxtInstalar.Text = "";
            Status("Pronto! O Windhawk está ligado. Escolha um visual abaixo e clique em Aplicar.");
        }
        else
        {
            TxtInstalar.Text = code == 0 ? "Instalou, mas a Aurora ainda não encontrou tudo. Feche e abra a Aurora." : WindhawkInstaller.Message(code);
            Status("A instalação não terminou.");
        }
    }

    void CarregarIniciar(string? escolhida = null)
    {
        var pronto = Windhawk.IsInstalled && Windhawk.ModInstalled(Windhawk.StartMod);
        string[] normal = RbEscuro.IsChecked == true
            ? ["#F02A2A2F", "#FF404048", "#A0FFFFFF", "#30FFFFFF"] : ["#F0F3F3F6", "#FFD9DAE0", "#A0303036", "#30000000"];
        var itens = new List<ThemeItem>
        {
            new("", "Normal do Windows  ·  Sem nenhum visual por cima") { Grupo = "Do Windows", Mini = Miniaturas.Iniciar("tudo", normal, _accent) },
        };
        var temas = pronto ? Windhawk.ListThemes(Windhawk.StartMod).Where(t => t.Key != "").ToList() : [];
        if (pronto)
        {
            // O formato do desenho vem do visual que o tema usa por baixo.
            itens.AddRange(AuroraThemes.List(Windhawk.StartMod).Select(t => new ThemeItem(t.Key, $"{t.Nome}  ·  {t.Descricao}")
            {
                Grupo = GrupoAurora,
                Mini = t.Cores is { Length: 4 } c
                    ? Miniaturas.Iniciar(t.Base switch { "RosePine" => "redondo", "Everblush" => "tudo", _ => "vidro" }, c, _accent, t.Brilho) : null,
            }));
            itens.AddRange(EscolhidosIniciar.Where(e => temas.Any(t => t.Key == e.Key)).Select(e => new ThemeItem(e.Key, $"{e.Nome}  ·  {e.Detalhe}")
                { Grupo = GrupoOutros, Mini = Miniaturas.Iniciar(e.Modelo, e.Cores, _accent) }));
            if (ChkTodosIniciar.IsChecked == true)
                itens.AddRange(temas.Where(t => !itens.Any(i => i.Key == t.Key)).Select(t => ExtraIniciar(t.Key, t.Label, GrupoTodosIniciar, normal)));
        }
        // O visual ligado agora aparece sempre, mesmo que não esteja na lista.
        var atual = pronto ? Windhawk.CurrentTheme(Windhawk.StartMod) ?? "" : "";
        foreach (var key in new[] { atual, escolhida ?? "" })
            if (!itens.Any(i => i.Key == key))
                itens.Add(ExtraIniciar(key, temas.FirstOrDefault(t => t.Key == key)?.Label ?? key, "Escolhido agora", normal));

        CmbIniciar.IsEnabled = ChkTodosIniciar.IsEnabled = pronto;
        CmbIniciar.ItemsSource = itens;
        var vista = System.Windows.Data.CollectionViewSource.GetDefaultView(itens);
        vista.GroupDescriptions.Clear();
        vista.GroupDescriptions.Add(new System.Windows.Data.PropertyGroupDescription(nameof(ThemeItem.Grupo)));
        CmbIniciar.SelectedItem = itens.First(i => i.Key == (escolhida ?? atual));
        CmbIniciar.ScrollIntoView(CmbIniciar.SelectedItem);
        TxtIniciar.Text = !pronto
            ? "Falta instalar o Windhawk e a extensão \"Windows 11 Start Menu Styler\": use o botão \"Instalar com 1 clique\" lá em cima."
            : (Windhawk.ModEnabled(Windhawk.StartMod) ? "" : "A extensão está desligada no Windhawk. ") +
              "A miniatura é só um desenho. Use \"Testar ao vivo\" para ver cada um no menu de verdade. Se travar, reinicie o PC ou use Desfazer tudo.";
    }

    void SelectAccent(Color c)
    {
        _accent = c;
        var match = Presets.Accents.FirstOrDefault(a => a.Color == c);
        foreach (var item in Presets.Accents)
        {
            if (AccentList.ItemContainerGenerator.ContainerFromItem(item) is ContentPresenter cp
                && VisualTreeHelper.GetChildrenCount(cp) > 0 && VisualTreeHelper.GetChild(cp, 0) is RadioButton rb)
                rb.IsChecked = item == match;
        }
        TxtCorAtual.Text = match != null ? match.Name : $"Cor atual do Windows (#{c.R:X2}{c.G:X2}{c.B:X2})";
        PedirPrevia();
    }

    void Accent_Checked(object sender, RoutedEventArgs e)
    {
        if (sender is RadioButton { Tag: AccentChoice a })
        {
            _accent = a.Color;
            TxtCorAtual.Text = a.Name;
            PedirPrevia();
        }
    }

    // ------------------------------------------------------------------ Prévia antes de aplicar

    bool _previaPedida;
    ImageSource? _papelAtual;
    string? _papelAtualDe;

    void PedirPrevia()
    {
        if (_previaPedida) return;
        _previaPedida = true;
        Dispatcher.BeginInvoke(() => { _previaPedida = false; DesenharPrevia(); }, System.Windows.Threading.DispatcherPriority.Background);
    }

    static ImageSource? Miniatura(string? arquivo)
    {
        try
        {
            if (string.IsNullOrEmpty(arquivo) || !System.IO.File.Exists(arquivo)) return null;
            var img = new System.Windows.Media.Imaging.BitmapImage();
            img.BeginInit();
            img.UriSource = new Uri(arquivo);
            img.DecodePixelWidth = 480;
            img.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
            img.EndInit();
            img.Freeze();
            return img;
        }
        catch (Exception) { return null; }
    }

    /// <summary>Desenha uma Área de Trabalho em miniatura com as escolhas de agora (nada muda no Windows).</summary>
    void DesenharPrevia()
    {
        DesenharPreviaEm(PreviaVisual);
        DesenharPreviaEm(PreviaInicio);
        IlustrarOpcoes();
    }

    void DesenharPreviaEm(System.Windows.Controls.Canvas c)
    {
        c.Children.Clear();
        double W = c.Width, H = c.Height;
        bool escuro = RbEscuro.IsChecked == true, vidro = ChkTransparencia.IsChecked == true;
        var acc = _accent;
        SolidColorBrush S(byte r, byte g, byte b, byte a = 255) => new(Color.FromArgb(a, r, g, b));
        void Add(UIElement e, double x, double y) { System.Windows.Controls.Canvas.SetLeft(e, x); System.Windows.Controls.Canvas.SetTop(e, y); c.Children.Add(e); }
        System.Windows.Shapes.Rectangle R(double w, double h, Brush fill, double rad = 0, Brush? stroke = null) =>
            new() { Width = w, Height = h, Fill = fill, RadiusX = rad, RadiusY = rad, Stroke = stroke, StrokeThickness = stroke == null ? 0 : 1 };

        // Fundo
        Brush fundo;
        string deOnde;
        if (RbPapelDegrade.IsChecked == true && _preset.Wallpaper.Length >= 5)
        {
            var p = _preset.Wallpaper;
            var g = new LinearGradientBrush(p[0], p[1], new Point(0, 0), new Point(1, 1));
            var dg = new DrawingGroup();
            dg.Children.Add(new GeometryDrawing(g, null, new RectangleGeometry(new Rect(0, 0, W, H))));
            void Blob(Color cor, double x, double y, double r)
            {
                var b = new RadialGradientBrush();
                b.GradientStops.Add(new GradientStop(Color.FromArgb(190, cor.R, cor.G, cor.B), 0));
                b.GradientStops.Add(new GradientStop(Color.FromArgb(0, cor.R, cor.G, cor.B), 1));
                dg.Children.Add(new GeometryDrawing(b, null, new EllipseGeometry(new Point(x * W, y * H), r * W, r * W)));
            }
            Blob(p[2], 0.18, 0.22, 0.48); Blob(p[3], 0.86, 0.72, 0.52); Blob(p[4], 0.52, 1.05, 0.40);
            fundo = new DrawingBrush(dg) { Stretch = Stretch.None, AlignmentX = AlignmentX.Left, AlignmentY = AlignmentY.Top, ViewboxUnits = BrushMappingMode.Absolute, Viewbox = new Rect(0, 0, W, H) };
            deOnde = $"degradê do visual \"{_preset.Name}\"";
        }
        else
        {
            string? arq = RbPapelImagem.IsChecked == true && _imagem != null ? _imagem : Native.GetWallpaper();
            if (arq != _papelAtualDe) { _papelAtual = Miniatura(arq); _papelAtualDe = arq; }
            fundo = _papelAtual != null ? new ImageBrush(_papelAtual) { Stretch = Stretch.UniformToFill } : S(0x30, 0x34, 0x48);
            deOnde = RbPapelImagem.IsChecked == true ? "sua imagem" : "papel de parede de agora";
        }
        c.Children.Add(R(W, H, fundo));

        // Janela
        Brush corpo = escuro ? S(0x20, 0x20, 0x22, vidro ? (byte)235 : (byte)255) : S(0xF6, 0xF6, 0xF8, vidro ? (byte)235 : (byte)255);
        Brush linha = escuro ? S(0x55, 0x58, 0x62) : S(0xC8, 0xCA, 0xD2);
        Brush texto = escuro ? S(0xE8, 0xE8, 0xEC) : S(0x22, 0x22, 0x26);
        Add(R(206, 124, corpo, 7, escuro ? S(0x40, 0x40, 0x48) : S(0xD8, 0xD8, 0xDE)), 70, 22);
        Add(new TextBlock { Text = "Minha janela", FontSize = 9, Foreground = texto }, 80, 27);
        for (int i = 0; i < 3; i++) Add(R(10, 1.4, texto), 236 + i * 13 + (i == 1 ? 0 : 0), 33);
        Add(R(120, 5, linha, 2.5), 80, 52);
        Add(R(160, 5, linha, 2.5), 80, 63);
        Add(R(96, 5, linha, 2.5), 80, 74);
        Add(R(58, 18, new SolidColorBrush(acc), 4), 80, 112);                        // botão na cor de destaque
        Add(new TextBlock { Text = "OK", FontSize = 9, Foreground = Brushes.White, FontWeight = FontWeights.SemiBold }, 102, 114);
        Add(R(58, 18, escuro ? S(0x34, 0x35, 0x3C) : S(0xE6, 0xE6, 0xEA), 4), 146, 112);
        var chk = R(11, 11, new SolidColorBrush(acc), 3); Add(chk, 80, 89);
        Add(R(70, 5, linha, 2.5), 96, 92);

        // Barra de tarefas
        bool corNaBarra = escuro && ChkCorNaBarra.IsChecked == true;
        var barraCor = corNaBarra ? SystemSettings.Shade(acc, -0.55) : escuro ? Color.FromRgb(0x1C, 0x1C, 0x20) : Color.FromRgb(0xEE, 0xEE, 0xF2);
        Add(R(W, 24, new SolidColorBrush(Color.FromArgb(vidro ? (byte)215 : (byte)255, barraCor.R, barraCor.G, barraCor.B))), 0, H - 24);
        int n = 6;
        double x0 = RbEsquerda.IsChecked == true ? 8 : (W - n * 20) / 2;
        for (int i = 0; i < n; i++)
        {
            Brush icone = i == 0 ? new SolidColorBrush(acc) : escuro ? S(0x8A, 0x8D, 0x98) : S(0x70, 0x73, 0x7E);
            Add(R(12, 12, icone, 3), x0 + i * 20 + 4, H - 18);
            if (i == 2) Add(R(8, 2, new SolidColorBrush(acc), 1), x0 + i * 20 + 6, H - 4);  // programa aberto
        }
        Add(new TextBlock { Text = "12:00", FontSize = 8, Foreground = escuro ? S(0xDD, 0xDD, 0xE2) : S(0x30, 0x30, 0x36) }, W - 34, H - 18);

        TxtPreviaVisual.Text = TxtPreviaInicio.Text = $"Tema {(escuro ? "escuro" : "claro")}, {TxtCorAtual.Text.ToLowerInvariant()}, {deOnde}. É só um desenho: nada muda até você clicar em Aplicar.";
    }

    void Tema_Changed(object sender, RoutedEventArgs e) =>
        ChkCorNaBarra.IsEnabled = RbEscuro.IsChecked == true;

    void Preset_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: Preset p }) return;
        EscolherVisual(p);
    }

    /// <summary>Preenche o painel com um visual. Devolve o que não existe neste PC.</summary>
    List<string> EscolherVisual(Preset p)
    {
        _preset = p;
        if (!TemaAuto.Enabled) (p.Dark ? RbEscuro : RbClaro).IsChecked = true;
        SelectAccent(p.Accent);
        ChkTransparencia.IsChecked = p.Transparency;
        ChkSombras.IsChecked = p.Sombras;
        ChkCorNaBarra.IsChecked = p.AccentOnTaskbar;
        (p.IconsLeft ? RbEsquerda : RbCentro).IsChecked = true;
        if (p.Wallpaper.Length >= 5)
            RbPapelDegrade.IsChecked = true;
        else if (p.Imagem != null)
        {
            _imagem = p.Imagem;
            TxtImagem.Text = $"Imagem do visual \"{p.Name}\"";
            RbPapelImagem.IsChecked = true;
        }
        else RbPapelManter.IsChecked = true;

        var faltou = new List<string>();
        if (p.Barra != null && !SelecionarTema(CmbBarra, p.Barra)) faltou.Add("barra");
        if (p.Iniciar != null && !SelecionarTema(CmbIniciar, p.Iniciar)) faltou.Add("Iniciar");
        if (p.Cursor != null)
        {
            if (LstCursores.ItemsSource is IEnumerable<CursorSet> sets && sets.FirstOrDefault(s => s.Name.Equals(p.Cursor, StringComparison.OrdinalIgnoreCase)) is { } set)
                LstCursores.SelectedItem = set;
            else faltou.Add("cursor (não existe neste PC)");
        }
        if (p.CursorSize is { } tam) SldCursor.Value = tam;
        _altTabPendente = p.AltTabEstilo != null ? (p.AltTabEstilo, p.AltTabFundo ?? "Escuro") : null;

        PedirPrevia();
        Status($"Visual \"{p.Name}\" escolhido. Clique em Aplicar para ver no Windows." +
               (faltou.Count > 0 ? " Ficou de fora: " + string.Join(", ", faltou) + "." : ""));
        return faltou;
    }

    /// <summary>Marca um visual na lista da barra ou do Iniciar. Devolve false se não dá (Windhawk faltando).</summary>
    static bool SelecionarTema(ListBox lista, string key)
    {
        if (!lista.IsEnabled || lista.ItemsSource is not List<ThemeItem> itens) return false;
        var item = itens.FirstOrDefault(i => i.Key == key);
        if (item == null)
        {
            if (key.StartsWith(AuroraThemes.Prefix)) return false; // tema da Aurora que esta versão não tem
            item = new ThemeItem(key, key) { Grupo = GrupoOutros };
            itens.Add(item);
            lista.Items.Refresh();
        }
        lista.SelectedItem = item;
        lista.ScrollIntoView(item);
        return true;
    }

    void AbrirVisual_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog { Title = "Abrir um visual da Aurora", Filter = "Visual da Aurora|*" + Visuais.Extensao };
        if (dlg.ShowDialog(this) != true) return;
        if (Visuais.Abrir(dlg.FileName) is { } p) EscolherVisual(p); // para guardar, depois é só Salvar visual
        else Status("Esse arquivo não é um visual da Aurora válido.");
    }

    void EscolherImagem_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog
        {
            Title = "Escolha a imagem do papel de parede",
            Filter = "Imagens|*.jpg;*.jpeg;*.png;*.bmp|Todos os arquivos|*.*",
        };
        if (dlg.ShowDialog(this) != true) return;
        _imagem = dlg.FileName;
        TxtImagem.Text = _imagem;
        RbPapelImagem.IsChecked = true;
        PedirPrevia();
    }

    // ------------------------------------------------------------------ Cursor

    void CarregarCursores()
    {
        var sets = Cursors.List();
        LstCursores.ItemsSource = sets;
        var atual = Cursors.CurrentName();
        LstCursores.SelectedItem = sets.FirstOrDefault(s => s.Name.Equals(atual, StringComparison.OrdinalIgnoreCase)) ?? sets[0];
        LstCursores.ScrollIntoView(LstCursores.SelectedItem);
        SldCursor.Value = Math.Clamp(Cursors.CurrentSize(), 32, 96);
        MostrarTamanho();
        TxtCursorPasta.Text = $"Para ter mais opções, coloque cada conjunto de cursores numa pasta dentro de {Cursors.UserFolder}.";
    }

    void Cursor_Selected(object sender, SelectionChangedEventArgs e)
    {
        if (LstCursores.SelectedItem is not CursorSet set) return;
        WinCursor? Load(string role, WinCursor fallback)
        {
            var file = Environment.ExpandEnvironmentVariables(set.Files.GetValueOrDefault(role, ""));
            try { return File.Exists(file) ? new WinCursor(file) : fallback; }
            catch (Exception) { return fallback; }
        }
        TesteSeta.Cursor = Load("Arrow", WinCursors.Arrow);
        TesteMao.Cursor = Load("Hand", WinCursors.Hand);
        TesteTexto.Cursor = Load("IBeam", WinCursors.IBeam);
        TesteEspera.Cursor = Load("Wait", WinCursors.Wait);
    }

    void Tamanho_Changed(object sender, RoutedPropertyChangedEventArgs<double> e) => MostrarTamanho();

    void MostrarTamanho()
    {
        if (TxtTamanho == null) return;
        int v = (int)SldCursor.Value;
        TxtTamanho.Text = v switch { 32 => "Normal", 48 => "Médio", 64 => "Grande", 80 => "Bem grande", _ => "Enorme" } + $" ({v})";
    }

    // ------------------------------------------------------------------ Ícones de pastas

    void CarregarIcones()
    {
        if (LstCoresPasta.ItemsSource == null)
        {
            LstCoresPasta.ItemsSource = IconMaker.Colors;
            LstSimbolos.ItemsSource = IconMaker.Symbols;
            LstSimbolos.SelectedIndex = 0;
            // As bolinhas só existem quando a aba aparece pela primeira vez; aí marca a primeira cor.
            LstCoresPasta.Loaded += (_, _) => MarcarCorPasta(IconMaker.Colors[0]);
            CriarAtalhos();
        }
        AtualizarPrevia();
        AtualizarPastasMudadas();
    }

    void MarcarCorPasta(FolderColor? alvo)
    {
        foreach (var c in IconMaker.Colors)
            if (LstCoresPasta.ItemContainerGenerator.ContainerFromItem(c) is ContentPresenter cp
                && VisualTreeHelper.GetChildrenCount(cp) > 0 && VisualTreeHelper.GetChild(cp, 0) is RadioButton rb)
                rb.IsChecked = alvo != null && c == alvo && _corPasta == c.Color;
    }

    void CriarAtalhos()
    {
        var perfil = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        (string Nome, string Caminho)[] atalhos =
        [
            ("Downloads", Path.Combine(perfil, "Downloads")),
            ("Documentos", Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)),
            ("Imagens", Environment.GetFolderPath(Environment.SpecialFolder.MyPictures)),
            ("Músicas", Environment.GetFolderPath(Environment.SpecialFolder.MyMusic)),
            ("Vídeos", Environment.GetFolderPath(Environment.SpecialFolder.MyVideos)),
        ];
        foreach (var (nome, caminho) in atalhos.Where(a => Directory.Exists(a.Caminho)))
        {
            var b = new Button { Content = nome, Margin = new Thickness(0, 0, 8, 0), Padding = new Thickness(12, 4, 12, 4), ToolTip = caminho };
            b.Click += (_, _) => DefinirPastas([caminho]);
            PainelAtalhos.Children.Add(b);
        }
    }

    void DefinirPastas(IEnumerable<string> pastas)
    {
        var ok = new List<string>();
        foreach (var p in pastas)
        {
            var motivo = FolderIcons.Refuse(p);
            if (motivo != null) { Status($"\"{Path.GetFileName(p)}\" ficou de fora: {motivo}."); continue; }
            ok.Add(p);
        }
        if (ok.Count == 0) return;
        _pastas = ok;
        TxtPasta.Text = ok.Count == 1 ? ok[0] : $"{ok.Count} pastas: " + string.Join(", ", ok.Select(Path.GetFileName));
        var nome = Path.GetFileName(ok[0].TrimEnd('\\'));
        TxtPreviaClaro.Text = TxtPreviaEscuro.Text = nome;
    }

    FolderSymbol SimboloEscolhido => LstSimbolos.SelectedItem as FolderSymbol ?? IconMaker.Symbols[0];

    FolderStyle EstiloEscolhido =>
        RbEstiloSuave.IsChecked == true ? FolderStyle.Suave : RbEstiloPlana.IsChecked == true ? FolderStyle.Plana : FolderStyle.Moderna;

    SymbolTint TintEscolhido =>
        RbTintBranca.IsChecked == true ? SymbolTint.Branca : RbTintEscura.IsChecked == true ? SymbolTint.Escura
        : RbTintCor.IsChecked == true ? SymbolTint.DaCor : SymbolTint.Automatica;

    void AtualizarPrevia()
    {
        if (ImgPrevia == null || LstSimbolos == null) return;
        var g = SimboloEscolhido.Glyph;
        var (e, ti) = (EstiloEscolhido, TintEscolhido);
        ImgPrevia.Source = IconMaker.Render(_corPasta, g, 256, e, ti);
        var m = IconMaker.Render(_corPasta, g, 48, e, ti);
        ImgPreviaClaro.Source = m;
        ImgPreviaEscuro.Source = m;
        ImgPrevia24.Source = IconMaker.Render(_corPasta, g, 24, e, ti);
        ImgPrevia16.Source = IconMaker.Render(_corPasta, g, 16, e, ti);
        IlustrarPastas();
    }

    void CorPasta_Checked(object sender, RoutedEventArgs e)
    {
        if (sender is RadioButton { Tag: FolderColor c }) { _corPasta = c.Color; AtualizarPrevia(); }
    }

    void CorLivre_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_ignorarCorLivre || SldTom == null || SldClaridade == null || !IsLoaded) return;
        _corPasta = IconMaker.FromHue(SldTom.Value, SldClaridade.Value);
        MarcarCorPasta(null);
        AtualizarPrevia();
    }

    void OpcaoIcone_Changed(object sender, RoutedEventArgs e) => AtualizarPrevia();

    void Simbolo_Changed(object sender, SelectionChangedEventArgs e) => AtualizarPrevia();

    void AtualizarPastasMudadas()
    {
        var lista = FolderIcons.Changes();
        LstPastasMudadas.ItemsSource = lista;
        TxtSemPastas.Visibility = lista.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    void EscolherPasta_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFolderDialog { Title = "Escolha as pastas que vão ganhar o ícone", Multiselect = true };
        if (dlg.ShowDialog(this) != true) return;
        DefinirPastas(dlg.FolderNames);
    }

    void ColocarIcone_Click(object sender, RoutedEventArgs e)
    {
        if (_pastas.Count == 0) { Status("Primeiro escolha as pastas (passo 1)."); return; }
        Status(ColocarNasPastas());
    }

    /// <summary>Coloca o ícone montado em todas as pastas escolhidas. Devolve a mensagem para mostrar.</summary>
    string ColocarNasPastas()
    {
        try
        {
            var icone = IconMaker.Save(_corPasta, SimboloEscolhido, EstiloEscolhido, TintEscolhido);
            var erros = new List<string>();
            foreach (var p in _pastas)
            {
                try { FolderIcons.SetIcon(p, icone); }
                catch (Exception ex) { erros.Add($"{Path.GetFileName(p)} ({ex.Message})"); }
            }
            FolderIcons.RefreshExplorerIcons();
            AtualizarPastasMudadas();
            var feitas = _pastas.Count - erros.Count;
            return (feitas > 0 ? $"{feitas} pasta(s) com ícone novo. " : "") +
                   (erros.Count > 0 ? "Não deu em: " + string.Join(", ", erros) + "." : "");
        }
        catch (Exception ex) { return "Não deu para colocar o ícone: " + ex.Message; }
    }

    void TirarIcone_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string pasta }) return;
        var problema = FolderIcons.Restore(pasta);
        FolderIcons.RefreshExplorerIcons();
        AtualizarPastasMudadas();
        Status(problema == null ? $"A pasta \"{Path.GetFileName(pasta)}\" voltou ao ícone de antes." : "Não deu: " + problema);
    }

    void Abas_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (e.OriginalSource != Abas || Abas.SelectedItem is not TabItem { Content: ScrollViewer sv } aba) return;
        if (Menu.SelectedItem is not Pagina { } p || p.Aba != aba) Menu.SelectedItem = _paginas.FirstOrDefault(x => x.Aba == aba);
        Dispatcher.BeginInvoke(() => sv.ScrollToTop(), System.Windows.Threading.DispatcherPriority.Loaded);
    }

    // ------------------------------------------------------------------ Testar ao vivo (Windhawk)

    async void AoVivo_Checked(object sender, RoutedEventArgs e)
    {
        _aplicadoBarra = Windhawk.CurrentTheme(Windhawk.TaskbarMod) ?? "";
        _aplicadoIniciar = Windhawk.CurrentTheme(Windhawk.StartMod) ?? "";
        TxtAoVivo.Text = "Esperando a permissão do Windows...";
        if (!await _previa.StartAsync())
        {
            BtnAoVivo.IsChecked = false;
            TxtAoVivo.Text = "A permissão foi negada, então o teste ao vivo não ligou.";
            return;
        }
        TxtAoVivo.Text = "Ligado! Clique nos visuais da lista e veja a barra e o Iniciar mudarem. Aplicar guarda; desligar volta ao de antes.";
        MostrarAoVivo();
    }

    void AoVivo_Unchecked(object sender, RoutedEventArgs e) => PararAoVivo(voltar: true);

    void PararAoVivo(bool voltar)
    {
        if (!_previa.Running) return;
        if (voltar)
        {
            if (Windhawk.ModInstalled(Windhawk.TaskbarMod)) _previa.Show(Windhawk.TaskbarMod, _aplicadoBarra);
            if (Windhawk.ModInstalled(Windhawk.StartMod)) _previa.Show(Windhawk.StartMod, _aplicadoIniciar);
        }
        _previa.Dispose();
        BtnAoVivo.IsChecked = false;
        TxtAoVivo.Text = "Desligado. Ligue de novo quando quiser testar outros visuais.";
    }

    void MostrarAoVivo()
    {
        if (!_previa.Running) return;
        if (CmbBarra.IsEnabled && CmbBarra.SelectedItem is ThemeItem b) _previa.Show(Windhawk.TaskbarMod, b.Key);
        if (CmbIniciar.IsEnabled && CmbIniciar.SelectedItem is ThemeItem i) _previa.Show(Windhawk.StartMod, i.Key);
    }

    void VisualBarra_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_previa.Running && CmbBarra.SelectedItem is ThemeItem b) _previa.Show(Windhawk.TaskbarMod, b.Key);
    }

    void VisualIniciar_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_previa.Running && CmbIniciar.SelectedItem is ThemeItem i) _previa.Show(Windhawk.StartMod, i.Key);
    }

    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        PararAoVivo(voltar: true); // fechar sem Aplicar devolve a barra ao visual de antes
        base.OnClosing(e);
    }

    // ------------------------------------------------------------------ Aplicar e desfazer

    /// <summary>soVisual: só a aparência, sem mexer em Área de Trabalho e ícones de pastas (troca de 1 clique em "Meus visuais").
    /// consertar: manda de novo também o que falhou na última conferência, mesmo que a escolha já esteja guardada. Devolve true só depois de conferir que tudo mudou.</summary>
    async Task<bool> Aplicar(bool soVisual = false, bool consertar = false)
    {
        if (_aplicando) return false;
        _ultimoSoVisual = soVisual;
        _ultimoPedido = null;
        // Só o que falhou: assim o conserto não pede permissão do Windows à toa.
        bool DeNovo(string? mod, string nome = "") => consertar && _falhas.Any(f => mod != null ? f.Mod == mod : f.Nome.Contains(nome));
        bool cursorDeNovo = DeNovo(null, "cursor"), barraDeNovo = DeNovo(Windhawk.TaskbarMod), iniciarDeNovo = DeNovo(Windhawk.StartMod);
        _falhas = [];
        Ocupada(true);
        try
        {
            string? papel = null;
            if (RbPapelDegrade.IsChecked == true) papel = Presets.MakeWallpaper(_preset);
            else if (RbPapelImagem.IsChecked == true && _imagem != null) papel = _imagem;

            var visual = new VisualSettings
            {
                Dark = RbEscuro.IsChecked == true,
                Accent = _accent,
                AccentOnTaskbar = ChkCorNaBarra.IsChecked == true,
                Transparency = ChkTransparencia.IsChecked == true,
                Shadows = ChkSombras.IsChecked == true,
                IconsLeft = RbEsquerda.IsChecked == true,
                ShowSearch = ChkPesquisa.IsChecked == true,
                ShowTaskView = ChkVisao.IsChecked == true,
                ShowWidgets = ChkWidgets.IsChecked == true,
                StartLayout = RbIniciarFixados.IsChecked == true ? 1 : RbIniciarRecomendados.IsChecked == true ? 2 : 0,
                StartRecentApps = ChkIniciarApps.IsChecked == true,
                StartRecentFiles = ChkIniciarArquivos.IsChecked == true,
                StartTips = ChkIniciarDicas.IsChecked == true,
                WallpaperPath = papel,
            };
            var problemas = SystemSettings.Apply(visual);

            // Cursor: só mexe se mudou alguma coisa.
            if (LstCursores.SelectedItem is CursorSet set &&
                (cursorDeNovo || !set.Name.Equals(Cursors.CurrentName(), StringComparison.OrdinalIgnoreCase) || (int)SldCursor.Value != Cursors.CurrentSize()))
            {
                try { Cursors.Apply(set, (int)SldCursor.Value); }
                catch (Exception ex) { problemas.Add("cursor (" + ex.Message + ")"); }
            }

            // Windhawk: barra e Iniciar num pedido de permissão só.
            var temas = new Dictionary<string, string>();
            if (_previa.Running)
            {
                MostrarAoVivo();
                if (CmbBarra.SelectedItem is ThemeItem pb) _aplicadoBarra = pb.Key;
                if (CmbIniciar.SelectedItem is ThemeItem pi) _aplicadoIniciar = pi.Key;
            }
            // Windhawk desligado: manda os visuais mesmo sem mudança, para a mesma permissão ligar ele de novo.
            var desligado = Windhawk.IsInstalled && !WindhawkServico.Rodando;
            if (CmbBarra.IsEnabled && CmbBarra.SelectedItem is ThemeItem tb && (desligado || barraDeNovo || tb.Key != (Windhawk.CurrentTheme(Windhawk.TaskbarMod) ?? "")))
                temas[Windhawk.TaskbarMod] = tb.Key;
            if (CmbIniciar.IsEnabled && CmbIniciar.SelectedItem is ThemeItem ti && (desligado || iniciarDeNovo || ti.Key != (Windhawk.CurrentTheme(Windhawk.StartMod) ?? "")))
                temas[Windhawk.StartMod] = ti.Key;
            if (!_previa.Running && temas.Count > 0 && Windhawk.PedirTemas(temas) is { } motivo)
            {
                if (temas.ContainsKey(Windhawk.TaskbarMod)) problemas.Add($"visual da barra ({motivo})");
                if (temas.ContainsKey(Windhawk.StartMod)) problemas.Add($"visual do Iniciar ({motivo})");
            }

            // Alt+Tab do visual pronto
            if (_altTabPendente is { } alt)
            {
                AltTab.Style = alt.Estilo;
                AltTab.Fundo = alt.Fundo;
                _altTabPendente = null;
                CarregarAltTab();
            }

            // Área de Trabalho
            if (!soVisual) try
            {
                if ((ChkMenuCompleto.IsChecked == true) != Limpeza.MenuCompleto) Limpeza.SetMenuCompleto(ChkMenuCompleto.IsChecked == true);
                if ((ChkEsconderIcones.IsChecked == true) != Limpeza.IconesEscondidos) Limpeza.SetIconesEscondidos(ChkEsconderIcones.IsChecked == true);
            }
            catch (Exception ex) { problemas.Add("Área de Trabalho (" + ex.Message + ")"); }
            if (!soVisual && (ChkSemSeta.IsChecked == true) != Limpeza.SemSeta)
            {
                bool tirar = ChkSemSeta.IsChecked == true;
                // Para voltar, devolve exatamente o que havia antes da Aurora (normalmente nada).
                var valor = tirar ? "tirar" : Limpeza.ParaVoltar(_snapshot.SetaAntes);
                if (!Limpeza.RequestSeta(valor)) problemas.Add("setinha dos atalhos (a permissão foi negada)");
            }
            if (!soVisual) PerguntarReiniciarExplorador();

            PapelAnimado.Refresh(); // a aurora acompanha a nova cor de destaque

            // Ícones de pastas: se há pastas escolhidas na aba, o Aplicar também coloca o ícone nelas.
            var pastas = !soVisual && _pastas.Count > 0 ? " " + ColocarNasPastas() : "";

            _ultimoPedido = new Conferencia.Pedido(visual)
            {
                Cursor = LstCursores.SelectedItem as CursorSet,
                TamanhoCursor = (int)SldCursor.Value,
                Barra = CmbBarra.IsEnabled ? (CmbBarra.SelectedItem as ThemeItem)?.Key : null,
                Iniciar = CmbIniciar.IsEnabled ? (CmbIniciar.SelectedItem as ThemeItem)?.Key : null,
                SemSeta = soVisual ? null : ChkSemSeta.IsChecked == true,
                MenuCompleto = soVisual ? null : ChkMenuCompleto.IsChecked == true,
                IconesEscondidos = soVisual ? null : ChkEsconderIcones.IsChecked == true,
            };
            return await Conferir(_ultimoPedido, problemas, pastas);
        }
        catch (Exception ex)
        {
            Status("Algo deu errado: " + ex.Message);
            return false;
        }
        finally { Ocupada(false); }
    }

    Conferencia.Pedido? _ultimoPedido;

    async void Aplicar_Click(object sender, RoutedEventArgs e) => await Aplicar();

    async void AplicarFechar_Click(object sender, RoutedEventArgs e)
    {
        if (await Aplicar()) Close();
    }

    void Desfazer_Click(object sender, RoutedEventArgs e)
    {
        var ok = MessageBox.Show(this,
            "Voltar o Windows exatamente como estava antes da Aurora?\n\n" +
            "Volta: cores, tema, barra, Menu Iniciar, cursor, papel de parede (e o animado), ícones de pastas, Alt+Tab e Área de Trabalho.",
            "Desfazer tudo", MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (ok != MessageBoxResult.Yes) return;

        PararAoVivo(voltar: true);
        Cursor = WinCursors.Wait;
        try
        {
            var problemas = _snapshot.Restore();
            PerguntarReiniciarExplorador();
            CarregarTudo();
            Status(problemas.Count == 0
                ? "Tudo voltou a ser como era antes."
                : "Voltou quase tudo, menos: " + string.Join(", ", problemas) + ".");
        }
        finally { Cursor = null; }
    }

    /// <summary>Quem tirou a setinha com uma versão antiga pode estar com os ícones pretos: troca pelo arquivo certo.</summary>
    void ConsertarSeta()
    {
        if (MessageBox.Show(this,
                "A versão anterior da Aurora tinha um defeito ao tirar a setinha dos atalhos: os ícones da Área de Trabalho podiam ficar pretos. " +
                "Esta versão conserta.\n\nO Windows vai pedir permissão, a barra de tarefas some e volta em uns segundos, e as janelas de pastas " +
                "abertas vão fechar. Consertar agora?",
                "Consertar os ícones pretos", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
        {
            Status("Sem problema: a Aurora pergunta de novo na próxima vez que abrir.");
            return;
        }
        if (!Limpeza.RequestSeta("tirar"))
        {
            Status("Os ícones não foram consertados: a permissão foi negada. A Aurora pergunta de novo na próxima vez que abrir.");
            return;
        }
        Limpeza.ReiniciarExplorador();
        Status("Pronto! Ícones da Área de Trabalho consertados.");
    }

    void PerguntarReiniciarExplorador()
    {
        if (!Limpeza.PrecisaReiniciar) return;
        var ok = MessageBox.Show(this,
            "Para a setinha dos atalhos e o menu do botão direito mudarem, o Explorador do Windows precisa reiniciar.\n\n" +
            "A barra de tarefas vai sumir e voltar em uns segundos, e as janelas de pastas abertas vão fechar. Reiniciar agora?",
            "Reiniciar o Explorador", MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (ok == MessageBoxResult.Yes) Limpeza.ReiniciarExplorador();
        else Limpeza.PrecisaReiniciar = false; // vale na próxima vez que o PC reiniciar
    }

    void Status(string text, bool manterBotao = false)
    {
        TxtStatus.Text = text;
        if (!manterBotao) BtnConsertar.Visibility = Visibility.Collapsed; // só vale para o aviso que está na tela
    }
}
