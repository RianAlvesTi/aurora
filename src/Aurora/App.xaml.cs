using System.Windows;

namespace Aurora;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        // Modo usado pelo próprio Aurora, com permissão de administrador, só para o Windhawk.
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
        if (Core.Snapshot.RecoverIsolatedData() > 0) Core.FolderIcons.RefreshExplorerIcons();
        new MainWindow().Show();
    }
}
