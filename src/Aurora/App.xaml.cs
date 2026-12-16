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
            int code = Core.Windhawk.ApplyElevated(e.Args[1]);
            Shutdown(code);
            return;
        }
        new MainWindow().Show();
    }
}
