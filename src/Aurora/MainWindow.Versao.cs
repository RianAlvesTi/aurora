using System.Windows;
using Aurora.Core;

namespace Aurora;

/// <summary>Cartão "Versão e ajuda": procurar e instalar versão nova, e copiar o relatório.</summary>
public partial class MainWindow
{
    Novidade? _novidade;
    bool _atualizando;

    /// <summary>Chamado quando o painel abre: avisa o motivo da abertura e procura versão nova sem atrapalhar.</summary>
    async void IniciarVersao()
    {
        TxtVersao.Text = $"Aurora {Instalacao.VersaoTexto}";
        Instalacao.LimparTemporarios();
        switch (App.Inicio)
        {
            case "instalado":
                Status("Aurora instalado! Ele está no Menu Iniciar e na Área de Trabalho, e dá para desinstalar em Configurações → Aplicativos.");
                break;
            case "atualizado":
                Status($"Aurora atualizado para a versão {Instalacao.VersaoTexto}. Tudo o que você tinha escolhido continua igual.");
                break;
            case { Length: > 0 } outro:
                Status("O Aurora foi instalado, mas algo falhou ao criar os atalhos (" + outro + ").");
                break;
        }
        if (Instalacao.Desenvolvimento)
        {
            TxtAtualizar.Text = "Esta é a cópia do projeto: ela é atualizada pelo próprio projeto, não pelo site.";
            BtnAtualizar.Visibility = Visibility.Collapsed;
            return;
        }
        await Procurar(silencioso: true);
    }

    async Task Procurar(bool silencioso)
    {
        BtnAtualizar.IsEnabled = false;
        if (!silencioso) TxtAtualizar.Text = "Procurando versão nova...";
        try
        {
            _novidade = await Instalacao.ProcurarAsync();
            if (_novidade is { } n)
            {
                TxtVersao.Text = $"Aurora {Instalacao.VersaoTexto} · versão {n.Texto} disponível";
                TxtAtualizar.Text = "Tem uma versão nova do Aurora. Clique em Atualizar agora: ele baixa (cerca de 60 MB), fecha, troca os arquivos e abre de novo em uns segundos. Tudo o que você escolheu continua igual.";
                BtnAtualizar.Content = "Atualizar agora";
                BtnAtualizar.Style = (Style)FindResource("AccentButtonStyle");
                TxtNovaVersao.Text = $"Versão {n.Texto} disponível";
                BtnNovaVersao.Visibility = Visibility.Visible;
            }
            else if (!silencioso) TxtAtualizar.Text = "Você já está na versão mais nova do Aurora.";
        }
        catch (Exception)
        {
            if (!silencioso) TxtAtualizar.Text = "Não deu para falar com o site do Aurora. Confira a internet e tente de novo.";
        }
        finally { BtnAtualizar.IsEnabled = true; }
    }

    async void Atualizar_Click(object sender, RoutedEventArgs e)
    {
        if (_atualizando) return;
        if (_novidade is not { } n) { await Procurar(silencioso: false); return; }

        _atualizando = true;
        BtnAtualizar.IsEnabled = BtnNovaVersao.IsEnabled = false;
        BarraAtualizar.Value = 0;
        BarraAtualizar.Visibility = Visibility.Visible;
        TxtAtualizar.Text = "Baixando a versão nova...";
        try
        {
            var exe = await Instalacao.BaixarAsync(n, new Progress<int>(p =>
            {
                BarraAtualizar.Value = p;
                TxtAtualizar.Text = $"Baixando a versão nova... {p}%";
            }));
            TxtAtualizar.Text = "Pronto. O Aurora vai fechar e abrir de novo já atualizado.";
            PararAoVivo(voltar: true);
            Instalacao.IniciarTroca(exe);
            Application.Current.Shutdown();
        }
        catch (Exception ex)
        {
            TxtAtualizar.Text = "A atualização não terminou (" + ex.Message + "). Nada foi trocado. Tente de novo mais tarde.";
            BarraAtualizar.Visibility = Visibility.Collapsed;
            BtnAtualizar.IsEnabled = BtnNovaVersao.IsEnabled = true;
            _atualizando = false;
        }
    }

    void NovaVersao_Click(object sender, RoutedEventArgs e) =>
        Mostrar(new Achado("", "", Pg(PgInicio), CartaoVersao));

    void Relatorio_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Clipboard.SetText(Relatorio.Gerar());
            TxtRelatorio.Text = "Relatório copiado! Agora cole (Ctrl+V) na conversa com quem está te ajudando.";
            Status("Relatório copiado.");
        }
        catch (Exception ex) { TxtRelatorio.Text = "Não deu para copiar (" + ex.Message + "). Tente de novo."; }
    }
}
