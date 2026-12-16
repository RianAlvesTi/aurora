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
}

public partial class MainWindow : Window
{
    Snapshot _snapshot = null!;
    Color _accent;
    Preset _preset = Presets.All[0];
    string? _imagem;
    string? _pasta;
    Color _corPasta = IconMaker.Colors[0].Color;

    /// <summary>Visuais da barra que combinam com o estilo limpo/Mac (aparecem primeiro, com estrela).</summary>
    static readonly string[] SugeridosBarra =
    [
        "DockLike", "TranslucentTaskbar", "SimplyTransparent", "FrostedAcrylic", "FluentGlass", "TintedGlass",
        "LiquidGlass2", "Luminosity_variant_Dock", "OS26_Liquid_Glass_variant_ClearMacDock",
        "OS26_Liquid_Glass_variant_DarkMacDock", "OS26_Liquid_Glass_variant_ClearMacDockCompact",
    ];

    static readonly string[] SugeridosIniciar =
    [
        "TranslucentStartMenu", "NoRecommendedSection", "LiquidGlass", "FluentGlass", "SideBySideMinimal",
    ];

    public MainWindow()
    {
        InitializeComponent();
        PresetList.ItemsSource = Presets.All;
        AccentList.ItemsSource = Presets.Accents;
        Loaded += (_, _) =>
        {
            // Primeira coisa: guardar como o Windows está (cada configuração só na primeira vez).
            _snapshot = Snapshot.EnsureCaptured();
            CarregarTudo();
            Dispatcher.BeginInvoke(() => Rolagem.ScrollToTop(), System.Windows.Threading.DispatcherPriority.ApplicationIdle);
            Status($"Tudo pronto. O jeito original do seu Windows está guardado desde {_snapshot.Created:dd/MM/yyyy HH:mm}.");
        };
    }

    void CarregarTudo()
    {
        LoadForm(SystemSettings.Read());
        RbPapelManter.IsChecked = true;
        CarregarWindhawk();
        CarregarCursores();
        CarregarIcones();
    }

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
    }

    void CarregarWindhawk()
    {
        CarregarCombo(CmbBarra, TxtBarra, Windhawk.TaskbarMod, SugeridosBarra, "Windows 11 Taskbar Styler");
        CarregarCombo(CmbIniciar, TxtIniciar, Windhawk.StartMod, SugeridosIniciar, "Windows 11 Start Menu Styler");
    }

    static void CarregarCombo(ComboBox combo, TextBlock info, string mod, string[] sugeridos, string nomeExtensao)
    {
        var pronto = Windhawk.IsInstalled && Windhawk.ModInstalled(mod);
        combo.IsEnabled = pronto;
        var itens = new List<ThemeItem> { new("", "Normal do Windows") };
        var temas = pronto ? Windhawk.ListThemes(mod).Where(t => t.Key != "").ToList() : [];
        itens.AddRange(temas.Where(t => sugeridos.Contains(t.Key)).Select(t => new ThemeItem(t.Key, "★ " + t.Label)));
        itens.AddRange(temas.Where(t => !sugeridos.Contains(t.Key)).Select(t => new ThemeItem(t.Key, t.Label)));

        var atual = pronto ? Windhawk.CurrentTheme(mod) ?? "" : "";
        if (!itens.Any(i => i.Key == atual)) itens.Add(new ThemeItem(atual, atual));
        combo.ItemsSource = itens;
        combo.SelectedItem = itens.First(i => i.Key == atual);

        info.Text = !Windhawk.IsInstalled
            ? "Para usar, instale o Windhawk (windhawk.net)."
            : !pronto
                ? $"No Windhawk, vá em Explorar e instale a extensão \"{nomeExtensao}\". Depois feche e abra o Aurora."
                : (Windhawk.ModEnabled(mod) ? "" : "A extensão está desligada no Windhawk. ") +
                  $"{temas.Count} visuais. ★ = combinam com o estilo limpo. Ao trocar, o Windows pede permissão. " +
                  "Se travar, reinicie o PC ou use Desfazer tudo.";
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
    }

    void Accent_Checked(object sender, RoutedEventArgs e)
    {
        if (sender is RadioButton { Tag: AccentChoice a })
        {
            _accent = a.Color;
            TxtCorAtual.Text = a.Name;
        }
    }

    void Tema_Changed(object sender, RoutedEventArgs e) =>
        ChkCorNaBarra.IsEnabled = RbEscuro.IsChecked == true;

    void Preset_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: Preset p }) return;
        _preset = p;
        (p.Dark ? RbEscuro : RbClaro).IsChecked = true;
        SelectAccent(p.Accent);
        ChkTransparencia.IsChecked = p.Transparency;
        ChkSombras.IsChecked = true;
        ChkCorNaBarra.IsChecked = false;
        (p.IconsLeft ? RbEsquerda : RbCentro).IsChecked = true;
        RbPapelDegrade.IsChecked = true;
        RbPapelDegrade.Content = $"Degradê do visual \"{p.Name}\"";
        Status($"Visual \"{p.Name}\" escolhido. Clique em Aplicar para ver no Windows.");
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
    }

    // ------------------------------------------------------------------ Cursor

    void CarregarCursores()
    {
        var sets = Cursors.List();
        LstCursores.ItemsSource = sets;
        var atual = Cursors.CurrentName();
        LstCursores.SelectedItem = sets.FirstOrDefault(s => s.Name.Equals(atual, StringComparison.OrdinalIgnoreCase)) ?? sets[0];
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
            LstCoresPasta.Loaded += (_, _) =>
            {
                if (LstCoresPasta.ItemContainerGenerator.ContainerFromIndex(0) is ContentPresenter cp
                    && VisualTreeHelper.GetChildrenCount(cp) > 0 && VisualTreeHelper.GetChild(cp, 0) is RadioButton { IsChecked: not true } rb
                    && _corPasta == IconMaker.Colors[0].Color)
                    rb.IsChecked = true;
            };
        }
        AtualizarPrevia();
        AtualizarPastasMudadas();
    }

    FolderSymbol SimboloEscolhido => LstSimbolos.SelectedItem as FolderSymbol ?? IconMaker.Symbols[0];

    void AtualizarPrevia()
    {
        var s = SimboloEscolhido;
        ImgPrevia.Source = IconMaker.Render(_corPasta, s.Glyph, 256);
        ImgPrevia48.Source = IconMaker.Render(_corPasta, s.Glyph, 48);
        ImgPrevia24.Source = IconMaker.Render(_corPasta, s.Glyph, 24);
    }

    void CorPasta_Checked(object sender, RoutedEventArgs e)
    {
        if (sender is RadioButton { Tag: FolderColor c }) { _corPasta = c.Color; AtualizarPrevia(); }
    }

    void Simbolo_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (ImgPrevia != null) AtualizarPrevia();
    }

    void AtualizarPastasMudadas()
    {
        var lista = FolderIcons.Changes();
        LstPastasMudadas.ItemsSource = lista;
        TxtSemPastas.Visibility = lista.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    void EscolherPasta_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFolderDialog { Title = "Escolha a pasta que vai ganhar o ícone" };
        if (dlg.ShowDialog(this) != true) return;
        var motivo = FolderIcons.Refuse(dlg.FolderName);
        if (motivo != null) { Status("Não deu: " + motivo + "."); return; }
        _pasta = dlg.FolderName;
        TxtPasta.Text = _pasta;
    }

    void ColocarIcone_Click(object sender, RoutedEventArgs e)
    {
        if (_pasta == null) { Status("Primeiro escolha a pasta (passo 1)."); return; }
        try
        {
            var icone = IconMaker.Save(_corPasta, SimboloEscolhido);
            FolderIcons.SetIcon(_pasta, icone);
            AtualizarPastasMudadas();
            Status($"Pronto! A pasta \"{Path.GetFileName(_pasta)}\" ganhou o ícone novo. " +
                   "Se não aparecer na hora, aperte F5 no Explorador de Arquivos.");
        }
        catch (Exception ex) { Status("Não deu para colocar o ícone: " + ex.Message); }
    }

    void TirarIcone_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string pasta }) return;
        var problema = FolderIcons.Restore(pasta);
        AtualizarPastasMudadas();
        Status(problema == null ? $"A pasta \"{Path.GetFileName(pasta)}\" voltou ao ícone de antes." : "Não deu: " + problema);
    }

    // ------------------------------------------------------------------ Aplicar e desfazer

    bool Aplicar()
    {
        Cursor = WinCursors.Wait;
        try
        {
            string? papel = null;
            if (RbPapelDegrade.IsChecked == true) papel = Presets.MakeWallpaper(_preset);
            else if (RbPapelImagem.IsChecked == true && _imagem != null) papel = _imagem;

            var problemas = SystemSettings.Apply(new VisualSettings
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
            });

            // Cursor: só mexe se mudou alguma coisa.
            if (LstCursores.SelectedItem is CursorSet set &&
                (!set.Name.Equals(Cursors.CurrentName(), StringComparison.OrdinalIgnoreCase) || (int)SldCursor.Value != Cursors.CurrentSize()))
            {
                try { Cursors.Apply(set, (int)SldCursor.Value); }
                catch (Exception ex) { problemas.Add("cursor (" + ex.Message + ")"); }
            }

            // Windhawk: barra e Iniciar num pedido de permissão só.
            var temas = new Dictionary<string, string>();
            if (CmbBarra.IsEnabled && CmbBarra.SelectedItem is ThemeItem tb && tb.Key != (Windhawk.CurrentTheme(Windhawk.TaskbarMod) ?? ""))
                temas[Windhawk.TaskbarMod] = tb.Key;
            if (CmbIniciar.IsEnabled && CmbIniciar.SelectedItem is ThemeItem ti && ti.Key != (Windhawk.CurrentTheme(Windhawk.StartMod) ?? ""))
                temas[Windhawk.StartMod] = ti.Key;
            if (temas.Count > 0 && !Windhawk.RequestThemes(temas))
                problemas.Add("visual da barra/Iniciar (a permissão foi negada)");

            Status(problemas.Count == 0
                ? "Pronto! Visual aplicado. As mudanças do Menu Iniciar aparecem na próxima vez que você abrir ele."
                : "Aplicado, menos: " + string.Join(", ", problemas) + ".");
            return problemas.Count == 0;
        }
        catch (Exception ex)
        {
            Status("Algo deu errado: " + ex.Message);
            return false;
        }
        finally { Cursor = null; }
    }

    void Aplicar_Click(object sender, RoutedEventArgs e) => Aplicar();

    void AplicarFechar_Click(object sender, RoutedEventArgs e)
    {
        if (Aplicar()) Close();
    }

    void Desfazer_Click(object sender, RoutedEventArgs e)
    {
        var ok = MessageBox.Show(this,
            "Voltar o Windows exatamente como estava antes do Aurora?\n\n" +
            "Volta: cores, tema, barra, Menu Iniciar, cursor, papel de parede e ícones de pastas.",
            "Desfazer tudo", MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (ok != MessageBoxResult.Yes) return;

        Cursor = WinCursors.Wait;
        try
        {
            var problemas = _snapshot.Restore();
            CarregarTudo();
            Status(problemas.Count == 0
                ? "Tudo voltou a ser como era antes."
                : "Voltou quase tudo, menos: " + string.Join(", ", problemas) + ".");
        }
        finally { Cursor = null; }
    }

    void Status(string text) => TxtStatus.Text = text;
}
