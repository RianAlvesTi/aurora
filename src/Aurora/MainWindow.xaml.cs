using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Aurora.Core;
using Microsoft.Win32;

namespace Aurora;

public partial class MainWindow : Window
{
    Snapshot _snapshot = null!;
    Color _accent;
    Preset _preset = Presets.All[0];
    string? _imagem;

    public MainWindow()
    {
        InitializeComponent();
        PresetList.ItemsSource = Presets.All;
        AccentList.ItemsSource = Presets.Accents;
        Loaded += (_, _) =>
        {
            // Primeira coisa: guardar como o Windows está (só na primeira vez que o Aurora abre).
            _snapshot = Snapshot.EnsureCaptured();
            LoadForm(SystemSettings.Read());
            RbPapelManter.IsChecked = true;
            // Começa sempre do topo da lista de opções.
            Dispatcher.BeginInvoke(() => Rolagem.ScrollToTop(), System.Windows.Threading.DispatcherPriority.ApplicationIdle);
            Status($"Tudo pronto. O jeito original do seu Windows está guardado desde {_snapshot.Created:dd/MM/yyyy HH:mm}.");
        };
    }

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
        LoadBarra();
    }

    void LoadBarra()
    {
        var pronto = Windhawk.IsInstalled && Windhawk.StylerInstalled;
        PanelBarra.IsEnabled = pronto;
        TxtWindhawk.Text = !Windhawk.IsInstalled
            ? "Para usar, instale o Windhawk (windhawk.net)."
            : !Windhawk.StylerInstalled
                ? "No Windhawk, instale a extensão \"Windows 11 Taskbar Styler\"."
                : (Windhawk.StylerEnabled ? "" : "A extensão está desligada no Windhawk. ") +
                  "Ao trocar, o Windows vai pedir permissão. Se a barra travar, reinicie o PC ou use Desfazer tudo.";
        var tema = Windhawk.CurrentTheme ?? "";
        (tema switch
        {
            "TranslucentTaskbar" => RbBarraVidro,
            "SimplyTransparent" => RbBarraTransparente,
            "DockLike" => RbBarraDock,
            _ => RbBarraNormal,
        }).IsChecked = true;
        if (tema != "" && !Windhawk.AllowedThemes.Contains(tema))
            TxtWindhawk.Text = $"Visual atual no Windhawk: {tema}. " + TxtWindhawk.Text;
    }

    string TemaBarraEscolhido() =>
        RbBarraVidro.IsChecked == true ? "TranslucentTaskbar"
        : RbBarraTransparente.IsChecked == true ? "SimplyTransparent"
        : RbBarraDock.IsChecked == true ? "DockLike"
        : "";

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

    bool Aplicar()
    {
        Cursor = System.Windows.Input.Cursors.Wait;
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
                WallpaperPath = papel,
            });

            var tema = TemaBarraEscolhido();
            if (PanelBarra.IsEnabled && tema != (Windhawk.CurrentTheme ?? ""))
            {
                if (!Windhawk.RequestTheme(tema)) problemas.Add("aparência da barra (a permissão foi negada)");
            }

            Status(problemas.Count == 0
                ? "Pronto! Visual aplicado."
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
            "Voltar o Windows exatamente como estava antes do Aurora (cores, tema, barra e papel de parede)?",
            "Desfazer tudo", MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (ok != MessageBoxResult.Yes) return;

        var problemas = _snapshot.Restore();
        LoadForm(SystemSettings.Read());
        RbPapelManter.IsChecked = true;
        Status(problemas.Count == 0
            ? "Tudo voltou a ser como era antes."
            : "Voltou quase tudo, menos: " + string.Join(", ", problemas) + ".");
    }

    void Status(string text) => TxtStatus.Text = text;
}
