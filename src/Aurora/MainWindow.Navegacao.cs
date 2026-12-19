using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Aurora.Core;

namespace Aurora;

/// <summary>Uma parte do painel, no menu do lado.</summary>
public sealed record Pagina(string Glifo, string Nome, TabItem Aba, string Descricao, string Quando, string Chaves);

/// <summary>Um quadrinho do "Como está agora" do Início.</summary>
public sealed record EstadoItem(string Glifo, string Nome, string Estado, Pagina Pagina);

/// <summary>Uma opção achada pela caixa "Procurar uma opção".</summary>
public sealed record Achado(string Texto, string Onde, Pagina Pagina, FrameworkElement? Alvo);

// Menu do lado, procurar opções, atalhos de teclado e o Início.
public partial class MainWindow
{
    List<Pagina> _paginas = [];
    List<(string Texto, string Busca, Pagina Pagina, FrameworkElement? Alvo)> _opcoes = [];

    Pagina Pg(TabItem aba) => _paginas.First(p => p.Aba == aba);

    void MontarMenu()
    {
        const string Aplicar = "Muda quando você clicar em Aplicar", NaHora = "Muda na hora";
        _paginas =
        [
            new("", "Início", PgInicio, "Visuais prontos e o resumo do que está ligado.", "", "inicio comeco resumo visual pronto salvar abrir compartilhar"),
            new("", "Cores", PgCores, "Tema claro ou escuro, cor de destaque e efeitos.", Aplicar,
                "tema escuro claro modo noturno noite dia horario automatico destaque cor transparencia vidro sombra"),
            new("", "Papel de parede", PgPapel, "A imagem de fundo e a aurora animada.", "Imagem: ao Aplicar  ·  Animado: na hora",
                "fundo wallpaper imagem foto animado aurora degrade"),
            new("", "Área de Trabalho", PgArea, "Deixa a Área de Trabalho mais limpa.", Aplicar,
                "desktop icones setinha seta atalho menu botao direito mais opcoes limpeza esconder"),
            new("", "Barra de tarefas", PgBarra, "Posição dos ícones, botões e o visual da barra.", "Ao Aplicar, ou na hora com \"Testar ao vivo\"",
                "taskbar barra tarefas windhawk centro esquerda widgets pesquisa tema"),
            new("", "Menu Iniciar", PgIniciar, "Organização e o visual do Iniciar.", "Ao Aplicar, ou na hora com \"Testar ao vivo\"",
                "start iniciar menu recomendados fixados windhawk tema"),
            new("", "Alt+Tab", PgAltTab, "Trocar de janela com estilo.", NaHora, "alt tab trocar janelas alternar circulo carrossel fundo"),
            new("", "Busca rápida", PgBusca, "Alt+Espaço para abrir programas e pastas digitando.", NaHora,
                "busca procurar pesquisar alt espaco lancador abrir programas contas calculadora"),
            new("", "Cursor", PgCursor, "A setinha do mouse e o tamanho dela.", Aplicar, "mouse ponteiro seta cursor tamanho"),
            new("", "Sons", PgSons, "Sons suaves para avisos e notificações.", NaHora, "som sons audio notificacao aviso erro sino"),
            new("", "Ícones de pastas", PgPastas, "Cor e símbolo nas suas pastas.", "Muda ao clicar em \"Colocar o ícone\"",
                "icone pasta pastas cor simbolo"),
        ];
        // O título grande da página já diz o nome: some o primeiro título igual a ele.
        foreach (var pg in _paginas)
            if (pg.Aba.Content is ScrollViewer { Content: StackPanel { Children.Count: > 0 } sp } && sp.Children[0] is TextBlock tb && tb.Text == pg.Nome)
                tb.Visibility = Visibility.Collapsed;
        Menu.ItemsSource = _paginas;
        var ultima = Ajudante.GetText("PainelPagina");
        Menu.SelectedItem = _paginas.FirstOrDefault(p => p.Nome == ultima) ?? _paginas[0];
        MontarIndiceOpcoes();
    }

    void Menu_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (Menu.SelectedItem is not Pagina p) return;
        if (Abas.SelectedItem != p.Aba) Abas.SelectedItem = p.Aba;
        TxtTituloPagina.Text = p.Nome;
        TxtSubtituloPagina.Text = p.Descricao;
        TxtQuando.Text = p.Quando;
        SeloQuando.Visibility = p.Quando.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        TopoWindhawk.Visibility = p.Aba == PgBarra || p.Aba == PgIniciar ? Visibility.Visible : Visibility.Collapsed;
        if (p.Aba == PgInicio) AtualizarInicio();
        try { Ajudante.SetText("PainelPagina", p.Nome); } catch (Exception) { }
    }

    void IrPara(int passo)
    {
        int i = (Menu.SelectedIndex + passo + _paginas.Count) % _paginas.Count;
        Menu.SelectedIndex = i;
    }

    // ------------------------------------------------------------------ teclado

    void Janela_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        bool ctrl = (Keyboard.Modifiers & ModifierKeys.Control) != 0, shift = (Keyboard.Modifiers & ModifierKeys.Shift) != 0;
        if (!ctrl) return;
        switch (e.Key)
        {
            case Key.F:
                TxtProcurar.Focus();
                TxtProcurar.SelectAll();
                e.Handled = true;
                break;
            case Key.S:
                if (BtnAplicar.IsEnabled) Aplicar();
                e.Handled = true;
                break;
            case Key.Tab:
                IrPara(shift ? -1 : 1);
                e.Handled = true;
                break;
            case Key.PageDown: IrPara(1); e.Handled = true; break;
            case Key.PageUp: IrPara(-1); e.Handled = true; break;
        }
    }

    // ------------------------------------------------------------------ procurar uma opção

    /// <summary>Junta o texto de todas as opções do painel (títulos, caixinhas, botões) para a caixa de procurar.</summary>
    void MontarIndiceOpcoes()
    {
        var secao = (Style)FindResource("Secao");
        var rotulo = (Style)FindResource("Rotulo");
        _opcoes = [];
        foreach (var pg in _paginas)
        {
            _opcoes.Add((pg.Nome, Dobrar(pg.Nome + " " + pg.Chaves), pg, null));
            var vistos = new HashSet<string>();
            void Andar(object o)
            {
                if (o is FrameworkElement)
                {
                    string? t = o switch
                    {
                        TextBlock tb when tb.Style == secao || tb.Style == rotulo => tb.Text,
                        ToggleButton tg when tg.Content is string s => s,
                        Button b when b.Content is string s => s,
                        _ => null,
                    };
                    if (t != null)
                    {
                        t = t.Replace("📁", "").Replace("...", "").Trim();
                        if (t.Length > 3 && t != pg.Nome && vistos.Add(t)) _opcoes.Add((t, Dobrar(t), pg, (FrameworkElement)o));
                    }
                }
                if (o is DependencyObject d)
                    foreach (var filho in LogicalTreeHelper.GetChildren(d)) Andar(filho);
            }
            Andar(pg.Aba.Content);
        }
        // Os cartões de instalação e "Testar ao vivo" ficam fora das páginas: entram como parte da Barra.
        _opcoes.Add(("Testar ao vivo", Dobrar("testar ao vivo previa barra iniciar"), Pg(PgBarra), BtnAoVivo));
        _opcoes.Add(("Instalar o Windhawk", Dobrar("instalar windhawk extensao"), Pg(PgBarra), CartaoInstalar));
    }

    static string Dobrar(string s)
    {
        var sb = new StringBuilder(s.Length);
        foreach (var ch in s.Normalize(NormalizationForm.FormD))
            if (System.Globalization.CharUnicodeInfo.GetUnicodeCategory(ch) != System.Globalization.UnicodeCategory.NonSpacingMark)
                sb.Append(char.ToLowerInvariant(ch));
        return sb.ToString();
    }

    void Procurar_Changed(object sender, TextChangedEventArgs e)
    {
        var q = Dobrar(TxtProcurar.Text.Trim());
        DicaProcurar.Visibility = TxtProcurar.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        if (q.Length == 0)
        {
            ListaAchados.Visibility = TxtNadaAchado.Visibility = Visibility.Collapsed;
            Menu.Visibility = Visibility.Visible;
            return;
        }
        var palavras = q.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var achados = _opcoes
            .Where(o => palavras.All(p => o.Busca.Contains(p) || p.Length >= 4 && o.Busca.Contains(p[..^1])))  // "seta" acha "setinha", "cores" acha "cor"
            .Select(o =>
            {
                var t = Dobrar(o.Texto);
                int pontos = t.StartsWith(q) ? 3 : t.Contains(" " + palavras[0]) ? 2 : t.Contains(palavras[0]) ? 1 : 0;
                if (o.Alvo == null) pontos += 2; // a página inteira vem antes
                return (o, pontos);
            })
            .OrderByDescending(x => x.pontos).ThenBy(x => x.o.Texto.Length)
            .Take(14)
            .Select(x => new Achado(x.o.Texto, x.o.Alvo == null ? "Parte do painel" : "em " + x.o.Pagina.Nome, x.o.Pagina, x.o.Alvo))
            .ToList();
        _mudandoAchado = true;
        ListaAchados.ItemsSource = achados;
        if (achados.Count > 0) ListaAchados.SelectedIndex = 0;
        _mudandoAchado = false;
        Menu.Visibility = Visibility.Collapsed;
        ListaAchados.Visibility = achados.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        TxtNadaAchado.Visibility = achados.Count > 0 ? Visibility.Collapsed : Visibility.Visible;
    }

    void Procurar_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Escape:
                TxtProcurar.Text = "";
                e.Handled = true;
                break;
            case Key.Down when ListaAchados.Visibility == Visibility.Visible:
                _mudandoAchado = true;
                ListaAchados.SelectedIndex = Math.Min(ListaAchados.SelectedIndex + 1, ListaAchados.Items.Count - 1);
                _mudandoAchado = false;
                ListaAchados.ScrollIntoView(ListaAchados.SelectedItem);
                e.Handled = true;
                break;
            case Key.Up when ListaAchados.Visibility == Visibility.Visible:
                _mudandoAchado = true;
                ListaAchados.SelectedIndex = Math.Max(ListaAchados.SelectedIndex - 1, 0);
                _mudandoAchado = false;
                ListaAchados.ScrollIntoView(ListaAchados.SelectedItem);
                e.Handled = true;
                break;
            case Key.Enter:
                if (ListaAchados.SelectedItem is Achado a) Mostrar(a);
                e.Handled = true;
                break;
        }
    }

    bool _mudandoAchado;

    /// <summary>Escolher um resultado (clique, toque ou leitor de tela) vai direto para ele; as setas só andam na lista.</summary>
    void Achados_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_mudandoAchado || ListaAchados.IsKeyboardFocusWithin || ListaAchados.SelectedItem is not Achado a) return;
        Dispatcher.BeginInvoke(() => Mostrar(a));
    }

    void Achados_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && ListaAchados.SelectedItem is Achado a) { Mostrar(a); e.Handled = true; }
        else if (e.Key == Key.Escape) { TxtProcurar.Text = ""; TxtProcurar.Focus(); e.Handled = true; }
    }

    void Achado_Click(object sender, MouseButtonEventArgs e)
    {
        if ((e.OriginalSource as DependencyObject) is { } d && ItemsControl.ContainerFromElement(ListaAchados, d) is ListBoxItem { Content: Achado a })
            Mostrar(a);
    }

    /// <summary>Vai até a opção achada e pisca o cartão dela.</summary>
    void Mostrar(Achado a)
    {
        TxtProcurar.Text = "";
        Menu.SelectedItem = a.Pagina;
        if (a.Alvo is not { } alvo) return;
        Dispatcher.BeginInvoke(() =>
        {
            if (a.Pagina.Aba.Content is ScrollViewer sv && alvo.IsDescendantOf(sv))
            {
                var p = alvo.TranslatePoint(new Point(0, 0), sv);
                sv.ScrollToVerticalOffset(Math.Max(0, sv.VerticalOffset + p.Y - 70));
            }
            Destacar(alvo);
        }, DispatcherPriority.ContextIdle);
    }

    void Destacar(FrameworkElement alvo)
    {
        var cartao = (Style)FindResource("Cartao");
        // O cartão onde a opção está (ou, para um título, o cartão logo abaixo dele).
        Border? b = null;
        for (DependencyObject? d = alvo; d != null; d = LogicalTreeHelper.GetParent(d))
            if (d is Border bd && (bd.Style == cartao || bd.Name == "CartaoInstalar")) { b = bd; break; }
        if (b == null && LogicalTreeHelper.GetParent(alvo) is Panel pai)
        {
            int i = pai.Children.IndexOf(alvo);
            for (int j = i + 1; j < pai.Children.Count && b == null; j++)
                if (pai.Children[j] is Border bd && bd.Style == cartao) b = bd;
        }
        if (b == null) { alvo.Focus(); return; }
        var destaque = TryFindResource("AccentFillColorDefaultBrush") as Brush ?? new SolidColorBrush(_accent);
        b.BorderBrush = destaque;
        b.BorderThickness = new Thickness(2);
        var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.8) };
        t.Tick += (_, _) =>
        {
            t.Stop();
            b.ClearValue(Border.BorderBrushProperty);
            b.ClearValue(Border.BorderThicknessProperty);
        };
        t.Start();
    }

    // ------------------------------------------------------------------ Início

    void AtualizarInicio()
    {
        if (_paginas.Count == 0) return;
        static string NomeTema(object? item) => item is ThemeItem t ? (t.Label.Split("  ·  ")[0].TrimStart('✦', '★', ' ').Split(':')[0]) : "Normal do Windows";
        string estiloAltTab = PainelEstilos.Children.OfType<RadioButton>().FirstOrDefault(r => (string)r.Tag == AltTab.Style)
            is { Content: StackPanel { Children.Count: > 1 } sp } && sp.Children[1] is TextBlock tb ? tb.Text : AltTab.Style;
        ListaEstado.ItemsSource = new List<EstadoItem>
        {
            new("", "Tema", (RbEscuro.IsChecked == true ? "Escuro" : "Claro")
                + (ChkTemaAuto.IsChecked == true ? $"  ·  troca sozinho ({CmbClaroAs.SelectedItem} / {CmbEscuroAs.SelectedItem})" : ""), Pg(PgCores)),
            new("", "Aurora animada no fundo", ChkPapelAnimado.IsChecked == true ? "Ligada" : "Desligada", Pg(PgPapel)),
            new("", "Visual da barra", NomeTema(CmbBarra.SelectedItem), Pg(PgBarra)),
            new("", "Visual do Iniciar", NomeTema(CmbIniciar.SelectedItem), Pg(PgIniciar)),
            new("", "Alt+Tab do Aurora", ChkAltTab.IsChecked == true ? "Ligado  ·  " + estiloAltTab : "Desligado", Pg(PgAltTab)),
            new("", "Busca rápida", ChkBusca.IsChecked == true ? "Ligada  ·  Alt+Espaço" : "Desligada", Pg(PgBusca)),
            new("", "Cursor", (LstCursores.SelectedItem as CursorSet)?.Name ?? "Do Windows", Pg(PgCursor)),
            new("", "Sons", Sons.Ativos ? "Sons do Aurora" : "Sons do Windows", Pg(PgSons)),
        };
        PedirPrevia();
    }

    void Estado_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: Pagina p }) Menu.SelectedItem = p;
    }
}
