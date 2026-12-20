using System.Windows;
using Aurora.Core;

namespace Aurora;

/// <summary>Depois de aplicar: a conferência e o botão "Tentar consertar", que só aparece quando algo não mudou.</summary>
public partial class MainWindow
{
    bool _aplicando, _ultimoSoVisual;
    List<Conferencia.Falha> _falhas = [];

    void Ocupada(bool sim)
    {
        _aplicando = sim;
        BtnAplicar.IsEnabled = BtnAplicarFechar.IsEnabled = BtnDesfazer.IsEnabled = BtnConsertar.IsEnabled = !sim;
        Cursor = sim ? System.Windows.Input.Cursors.Wait : null;
    }

    /// <summary>Confere tudo e junta com o que já falhou ao aplicar, sem falar da mesma coisa duas vezes.</summary>
    async Task<bool> Conferir(Conferencia.Pedido pedido, List<string> problemas, string extra, int segundos = 10)
    {
        Status("Aplicado. Conferindo se tudo mudou mesmo...");
        _falhas = (await Conferencia.ConferirComCalma(pedido, segundos)).Where(f => !problemas.Any(p => p.StartsWith(f.Nome + " ("))).ToList();
        var tudo = problemas.Concat(_falhas.Select(f => f.ToString())).ToList();
        Status((tudo.Count == 0
            ? "Pronto! Tudo aplicado e conferido. O Menu Iniciar muda na próxima vez que você abrir ele."
            : "Quase tudo mudou, menos: " + string.Join(", ", tudo) + ".") + extra);
        // O que o próprio Windows protege não adianta tentar de novo; permissão negada e o resto, sim.
        bool temConserto = _falhas.Count > 0 || problemas.Any(p => p.Contains("permissão foi negada"));
        BtnConsertar.Visibility = temConserto ? Visibility.Visible : Visibility.Collapsed;
        return tudo.Count == 0;
    }

    async void Consertar_Click(object sender, RoutedEventArgs e)
    {
        if (Ajudante.Available && !Ajudante.Running) // sem mudar nenhuma escolha, só abre ele de novo
            try { Ajudante.Notify(); } catch (Exception) { }

        // Primeiro manda tudo de novo. Na mesma permissão, liga o Windhawk e a extensão, se estiverem desligados.
        if (await Aplicar(_ultimoSoVisual, consertar: true) || _ultimoPedido is not { } pedido) return;

        // A escolha está guardada e o Windhawk está ligado, mas ele não entrou na barra ou no Iniciar: é preciso reabrir.
        var fora = _falhas.Where(f => f.Mod != null && Conferencia.Carregada(f.Mod) == false && WindhawkServico.Rodando).ToList();
        if (fora.Count > 0)
        {
            if (fora.Any(f => f.Mod == Windhawk.TaskbarMod))
            {
                if (MessageBox.Show(this,
                        "O Windhawk está ligado, mas ainda não conseguiu entrar na barra de tarefas. Reiniciar o Explorador costuma resolver.\n\n" +
                        "A barra vai sumir e voltar em uns segundos, e as janelas de pastas abertas vão fechar. Reiniciar agora?",
                        "Consertar a barra", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
                Limpeza.ReiniciarExplorador();
            }
            if (fora.Any(f => f.Mod == Windhawk.StartMod)) Conferencia.ReabrirIniciar();
            Ocupada(true);
            try { if (await Conferir(pedido, [], "", 20)) return; }
            finally { Ocupada(false); }
        }
        if (_falhas.Count > 0)
            Status(TxtStatus.Text + " Reinicie o PC e abra a Aurora de novo. Se continuar assim, use \"Copiar relatório\", na página Início, e mande para quem está te ajudando.", manterBotao: true);
    }
}
