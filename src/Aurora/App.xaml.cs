using System.Windows;

namespace Aurora;

public partial class App : Application
{
    /// <summary>Por que o painel abriu: "instalado", "atualizado" ou vazio.</summary>
    public static string Inicio { get; private set; } = "";

    void Atualizar(string destino, int pid)
    {
        ShutdownMode = ShutdownMode.OnExplicitShutdown;
        var janela = new Window
        {
            Title = "Aurora", Width = 380, Height = 130, ResizeMode = ResizeMode.NoResize, WindowStyle = WindowStyle.ToolWindow,
            WindowStartupLocation = WindowStartupLocation.CenterScreen, Topmost = true,
            Content = new System.Windows.Controls.TextBlock
            {
                Text = $"Atualizando a Aurora para a versão {Core.Instalacao.VersaoTexto}...\nSó uns segundos.",
                Margin = new Thickness(22), FontSize = 14, TextWrapping = TextWrapping.Wrap,
            },
        };
        janela.Show();
        Task.Run(() =>
        {
            int codigo;
            try { codigo = Core.Instalacao.TrocarArquivos(destino, pid); }
            catch (Exception) { codigo = 1; }
            Dispatcher.Invoke(() =>
            {
                janela.Close();
                if (codigo != 0)
                    MessageBox.Show("Não deu para terminar a atualização. Feche a Aurora (e o ícone dela, se houver) e tente de novo, " +
                                    "ou baixe a versão nova pelo site da Aurora.", "Aurora", MessageBoxButton.OK, MessageBoxImage.Warning);
                Shutdown(codigo);
            });
        });
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        // Modo usado pela própria Aurora, com permissão de administrador, só para o Windhawk.
        if (e.Args.Length >= 2 && e.Args[0] == "--windhawk")
        {
            Shutdown(Core.Windhawk.ApplyElevated(e.Args.Skip(1)));
            return;
        }
        // Instalar o Windhawk e as extensões (com permissão de administrador).
        if (e.Args.Length == 1 && e.Args[0] == "--windhawk-instalar")
        {
            Shutdown(Core.WindhawkInstaller.RunElevated());
            return;
        }
        // Ajudante temporário do "Testar ao vivo" (também com permissão de administrador).
        if (e.Args.Length == 2 && e.Args[0] == "--windhawk-previa")
        {
            Shutdown(Core.WindhawkPreview.RunHelper(e.Args[1]));
            return;
        }
        // Tirar ou devolver a setinha dos atalhos (com permissão de administrador).
        if (e.Args.Length == 2 && e.Args[0] == "--seta")
        {
            Shutdown(Core.Limpeza.RunElevated(e.Args[1]));
            return;
        }
        // Atualizar: roda na Aurora nova, de dentro da pasta temporária, e troca os arquivos da pasta antiga.
        if (e.Args.Length == 3 && e.Args[0] == "--atualizar" && int.TryParse(e.Args[2], out var pid))
        {
            Atualizar(e.Args[1], pid);
            return;
        }
        // "Desinstalar" de Configurações → Aplicativos.
        if (e.Args.Length == 1 && e.Args[0] == "--desinstalar")
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            Core.Instalacao.Desinstalar(
                texto => MessageBox.Show(texto, "Desinstalar a Aurora", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes,
                texto => MessageBox.Show(texto, "Aurora", MessageBoxButton.OK, MessageBoxImage.Information));
            Shutdown(0);
            return;
        }
        if (e.Args.Length == 1 && e.Args[0] == "--instalado")
        {
            try { Core.Instalacao.Registrar(); Inicio = "instalado"; }
            catch (Exception ex) { Inicio = "instalado com problema: " + ex.Message; }
        }
        if (e.Args.Length == 1 && e.Args[0] == "--atualizado") Inicio = "atualizado";
        if (Core.Snapshot.RecoverIsolatedData() > 0) Core.FolderIcons.RefreshExplorerIcons();
        new MainWindow().Show();
    }
}
