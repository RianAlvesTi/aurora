using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Aurora.Core;
using Microsoft.Win32;

namespace Aurora;

/// <summary>Parte "Meus visuais" da página Início: salvar com nome e trocar com 1 clique.</summary>
public partial class MainWindow
{
    void CarregarMeusVisuais()
    {
        var lista = MeusVisuais.Listar();
        ListaMeusVisuais.ItemsSource = lista;
        TxtMeusVisuais.Text = lista.Count == 0
            ? "Deixe o Windows do seu jeito, clique em Salvar visual e dê um nome, como \"Noite\" ou \"Trabalho\". Depois é só clicar nele para voltar a esse visual."
            : "Clique num visual para usar na hora. Ele troca cores, papel de parede, barra, Iniciar, Alt+Tab e cursor. O Windows pede permissão quando a barra ou o Iniciar mudam.";
    }

    /// <summary>Junta as escolhas que estão no painel agora.</summary>
    Visuais.Arquivo VisualDoPainel(string nome) => new()
    {
        Nome = nome,
        Escuro = RbEscuro.IsChecked == true,
        Destaque = $"#{_accent.R:X2}{_accent.G:X2}{_accent.B:X2}",
        Transparencia = ChkTransparencia.IsChecked == true,
        Sombras = ChkSombras.IsChecked == true,
        CorNaBarra = ChkCorNaBarra.IsChecked == true,
        IconesEsquerda = RbEsquerda.IsChecked == true,
        Barra = CmbBarra.IsEnabled && CmbBarra.SelectedItem is ThemeItem b ? b.Key : null,
        Iniciar = CmbIniciar.IsEnabled && CmbIniciar.SelectedItem is ThemeItem i ? i.Key : null,
        Cursor = LstCursores.SelectedItem is CursorSet { DaPessoa: false } c ? c.Name : null,
        TamanhoCursor = (int)SldCursor.Value,
        AltTab = _altTabPendente?.Estilo ?? AltTab.Style,
        AltTabFundo = _altTabPendente?.Fundo ?? AltTab.Fundo,
        Degrade = RbPapelDegrade.IsChecked == true && _preset.Wallpaper.Length >= 5 ? Visuais.Cores(_preset.Wallpaper) : null,
        PapelAnimado = PapelAnimado.Enabled,
    };

    void GuardarVisual(string nome, string? pasta)
    {
        try
        {
            var v = VisualDoPainel(nome);
            var imagem = v.Degrade != null ? null : RbPapelImagem.IsChecked == true && _imagem != null ? _imagem : MeusVisuais.PapelDeAgora();
            MeusVisuais.Salvar(v, imagem, FotoDaPrevia(), pasta);
            CarregarMeusVisuais();
            Status($"Visual \"{nome}\" salvo em Meus visuais. Para voltar a ele, é só clicar.");
        }
        catch (Exception ex) { Status("Não deu para salvar: " + ex.Message); }
    }

    /// <summary>A prévia desenhada, como imagem (é a miniatura do visual salvo).</summary>
    BitmapSource FotoDaPrevia()
    {
        var c = new Canvas { Width = 360, Height = 214, ClipToBounds = true };
        DesenharPreviaEm(c);
        c.Measure(new Size(360, 214));
        c.Arrange(new Rect(0, 0, 360, 214));
        c.UpdateLayout();
        var bmp = new RenderTargetBitmap(720, 428, 192, 192, PixelFormats.Pbgra32);
        bmp.Render(c);
        return bmp;
    }

    void SalvarVisual_Click(object sender, RoutedEventArgs e)
    {
        if (PedirNome("Salvar visual", "Nome do visual (por exemplo: Noite, Trabalho, Jogos)", "", "Salvar") is not { } nome) return;
        var igual = MeusVisuais.Achar(nome);
        if (igual != null && MessageBox.Show(this, $"Já existe um visual chamado \"{igual.Nome}\".\n\nTrocar ele pelo visual de agora?",
                "Salvar visual", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        GuardarVisual(nome, igual?.Pasta);
    }

    /// <summary>1 clique: preenche o painel com o visual e já aplica.</summary>
    async void MeuVisual_Click(object sender, RoutedEventArgs e)
    {
        if (_aplicando || sender is not FrameworkElement { Tag: MeuVisual m }) return;
        var faltou = EscolherVisual(m.Visual);
        if (m.Visual.PapelAnimado is { } animado && animado != PapelAnimado.Enabled && Ajudante.Available)
        {
            if (PapelAnimado.Set(animado) is { } problema) faltou.Add(problema);
            CarregarPapelAnimado();
        }
        var certo = await Aplicar(soVisual: true);
        AtualizarInicio();
        Status((certo ? $"Pronto! Visual \"{m.Nome}\" aplicado e conferido. O Menu Iniciar muda na próxima vez que você abrir ele." : TxtStatus.Text)
               + (faltou.Count > 0 ? " Ficou de fora: " + string.Join(", ", faltou) + "." : "")
               + (TemaAuto.Enabled && m.Visual.Dark != (RbEscuro.IsChecked == true) ? " O tema claro ou escuro continua no automático (página Cores)." : ""), manterBotao: true);
    }

    void MeuVisualMenu_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: MeuVisual m } botao) return;
        var menu = new ContextMenu { PlacementTarget = botao };
        void Item(string texto, Action acao)
        {
            var mi = new MenuItem { Header = texto };
            mi.Click += (_, _) => acao();
            menu.Items.Add(mi);
        }
        Item("Usar agora", () => MeuVisual_Click(botao, new RoutedEventArgs()));
        Item("Só preencher o painel, para mudar algo antes", () => EscolherVisual(m.Visual));
        menu.Items.Add(new Separator());
        Item("Trocar pelo visual de agora", () =>
        {
            if (MessageBox.Show(this, $"Trocar o conteúdo de \"{m.Nome}\" pelas escolhas que estão no painel agora?", "Meus visuais",
                    MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes) GuardarVisual(m.Nome, m.Pasta);
        });
        Item("Mudar o nome...", () => RenomearVisual(m));
        Item("Mandar para um amigo...", () => ExportarVisual(m));
        menu.Items.Add(new Separator());
        Item("Apagar", () => ApagarVisual(m));
        menu.IsOpen = true;
    }

    void RenomearVisual(MeuVisual m)
    {
        if (PedirNome("Mudar o nome", "Novo nome do visual", m.Nome, "Mudar") is not { } nome || nome == m.Nome) return;
        if (MeusVisuais.Achar(nome) is { } outro && outro.Pasta != m.Pasta) { Status($"Já existe um visual chamado \"{outro.Nome}\". Escolha outro nome."); return; }
        try { MeusVisuais.Renomear(m, nome); CarregarMeusVisuais(); Status($"Agora o visual se chama \"{nome}\"."); }
        catch (Exception ex) { Status("Não deu para mudar o nome: " + ex.Message); }
    }

    void ExportarVisual(MeuVisual m)
    {
        var dlg = new SaveFileDialog
        {
            Title = "Mandar o visual para um amigo", FileName = Visuais.NomeDeArquivo(m.Nome) + Visuais.Extensao,
            Filter = "Visual da Aurora|*" + Visuais.Extensao, DefaultExt = Visuais.Extensao,
        };
        if (dlg.ShowDialog(this) != true) return;
        try
        {
            MeusVisuais.Exportar(m, dlg.FileName);
            Status($"Visual salvo em {dlg.FileName}. Mande esse arquivo para o seu amigo: ele abre em \"Abrir de um arquivo\". A imagem de fundo não vai junto.");
        }
        catch (Exception ex) { Status("Não deu para salvar: " + ex.Message); }
    }

    void ApagarVisual(MeuVisual m)
    {
        if (MessageBox.Show(this, $"Apagar o visual \"{m.Nome}\"?\n\nEle vai para a Lixeira. O Windows continua como está.", "Meus visuais",
                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        try { MeusVisuais.Apagar(m); Status($"Visual \"{m.Nome}\" apagado. Se mudar de ideia, ele está na Lixeira."); }
        catch (Exception ex) { Status("Não deu para apagar: " + ex.Message); }
        CarregarMeusVisuais();
    }

    /// <summary>Janelinha que pede um nome. Devolve null se a pessoa desistir.</summary>
    string? PedirNome(string titulo, string pergunta, string inicial, string botao)
    {
        var caixa = new TextBox { Text = inicial, MaxLength = MeusVisuais.MaxNome, Margin = new Thickness(0, 10, 0, 16) };
        System.Windows.Automation.AutomationProperties.SetName(caixa, pergunta);
        var ok = new Button { Content = botao, IsDefault = true, Padding = new Thickness(20, 7, 20, 7), Style = (Style)FindResource("AccentButtonStyle") };
        var nao = new Button { Content = "Cancelar", IsCancel = true, Padding = new Thickness(16, 7, 16, 7), Margin = new Thickness(8, 0, 0, 0) };
        var janela = new Window
        {
            Title = titulo, Owner = this, Width = 440, SizeToContent = SizeToContent.Height, ResizeMode = ResizeMode.NoResize,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, ShowInTaskbar = false,
            Content = new StackPanel
            {
                Margin = new Thickness(22),
                Children =
                {
                    new TextBlock { Text = pergunta, TextWrapping = TextWrapping.Wrap }, caixa,
                    new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Children = { ok, nao } },
                },
            },
        };
        void Conferir() => ok.IsEnabled = caixa.Text.Trim().Length > 0;
        caixa.TextChanged += (_, _) => Conferir();
        ok.Click += (_, _) => janela.DialogResult = true;
        janela.Loaded += (_, _) => { caixa.Focus(); caixa.SelectAll(); };
        Conferir();
        return janela.ShowDialog() == true ? caixa.Text.Trim() : null;
    }
}
