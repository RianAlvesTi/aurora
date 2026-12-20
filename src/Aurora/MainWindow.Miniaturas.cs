using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using Aurora.Core;

namespace Aurora;

/// <summary>Põe um desenho em cima de cada opção de "escolha uma".</summary>
public partial class MainWindow
{
    /// <summary>Troca o texto da opção por desenho + texto (ou só atualiza, se já tiver o desenho).</summary>
    static void Ilustrar(RadioButton rb, ImageSource desenho, string? nome = null, double largura = Miniaturas.W, double altura = Miniaturas.H)
    {
        if (rb.Content is StackPanel sp && sp.Children.Count == 2 && sp.Children[0] is Image img && sp.Children[1] is TextBlock txt)
        {
            img.Source = desenho;
            if (nome != null) txt.Text = nome;
        }
        else
        {
            nome ??= rb.Content as string ?? "";
            var novo = new StackPanel { Margin = new Thickness(2, 2, 0, 0) };
            novo.Children.Add(new Image { Source = desenho, Width = largura, Height = altura, HorizontalAlignment = HorizontalAlignment.Left });
            novo.Children.Add(new TextBlock { Text = nome, Margin = new Thickness(0, 6, 0, 0), TextWrapping = TextWrapping.Wrap, MaxWidth = 124 });
            rb.Content = novo;
            rb.MinWidth = 0;
            rb.VerticalContentAlignment = rb.VerticalAlignment = VerticalAlignment.Top;
        }
        if (nome != null) AutomationProperties.SetName(rb, nome); // para o leitor de tela e para "Procurar uma opção"
    }

    /// <summary>Desenhos que acompanham a cor de destaque, o tema e a imagem escolhidos.</summary>
    void IlustrarOpcoes()
    {
        bool escuro = RbEscuro.IsChecked == true;
        Ilustrar(RbClaro, Miniaturas.Tema(false, _accent));
        Ilustrar(RbEscuro, Miniaturas.Tema(true, _accent));
        Ilustrar(RbCentro, Miniaturas.PosicaoBarra(false));
        Ilustrar(RbEsquerda, Miniaturas.PosicaoBarra(true));
        Ilustrar(RbIniciarPadrao, Miniaturas.Organizacao(3, 2, escuro, _accent));
        Ilustrar(RbIniciarFixados, Miniaturas.Organizacao(4, 1, escuro, _accent));
        Ilustrar(RbIniciarRecomendados, Miniaturas.Organizacao(2, 3, escuro, _accent));

        var atual = Native.GetWallpaper();
        if (atual != _miniAtualDe) { _miniAtual = Miniatura(atual); _miniAtualDe = atual; }
        if (_imagem != _miniImagemDe) { _miniImagem = Miniatura(_imagem); _miniImagemDe = _imagem; }
        var degrade = _preset.Wallpaper.Length >= 5 ? _preset : Presets.All[0];
        Ilustrar(RbPapelManter, Miniaturas.Foto(_miniAtual));
        Ilustrar(RbPapelDegrade, Miniaturas.Degrade(degrade.Wallpaper), $"Degradê \"{degrade.Name}\"");
        Ilustrar(RbPapelImagem, Miniaturas.Foto(_miniImagem));
    }

    ImageSource? _miniAtual, _miniImagem;
    string? _miniAtualDe, _miniImagemDe;

    /// <summary>Estilo da pasta e cor do símbolo, desenhados com a pasta que está sendo montada.</summary>
    void IlustrarPastas()
    {
        var g = SimboloEscolhido.Glyph;
        var comSimbolo = g == "" ? IconMaker.Symbols.First(s => s.Glyph != "").Glyph : g;
        void Pasta(RadioButton rb, FolderStyle estilo, SymbolTint tint, string simbolo) =>
            Ilustrar(rb, IconMaker.Render(_corPasta, simbolo, 96, estilo, tint), largura: 56, altura: 56);
        Pasta(RbEstiloModerna, FolderStyle.Moderna, TintEscolhido, g);
        Pasta(RbEstiloSuave, FolderStyle.Suave, TintEscolhido, g);
        Pasta(RbEstiloPlana, FolderStyle.Plana, TintEscolhido, g);
        Pasta(RbTintAuto, EstiloEscolhido, SymbolTint.Automatica, comSimbolo);
        Pasta(RbTintBranca, EstiloEscolhido, SymbolTint.Branca, comSimbolo);
        Pasta(RbTintEscura, EstiloEscolhido, SymbolTint.Escura, comSimbolo);
        Pasta(RbTintCor, EstiloEscolhido, SymbolTint.DaCor, comSimbolo);
    }
}
