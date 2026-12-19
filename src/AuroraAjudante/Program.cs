using System.Threading;
using AuroraAjudante;

Win.SetProcessDpiAwarenessContext(-4); // nitidez certa em telas com zoom (por monitor)

// Demonstração (usada pelo painel no botão "Ver agora" e nos testes): abre sozinho, passa por algumas
// janelas e fecha sem trocar de janela.
if (args.Length >= 1 && args[0] == "--papel-teste")
    return new Troca { PapelTeste = args.Length >= 2 && int.TryParse(args[1], out var s) ? s : 10 }.Run();
// Abre a busca rápida com um texto já digitado e fecha depois de uns segundos (painel e testes).
if (args.Length >= 1 && args[0] == "--busca-demo")
{
    var b = new Busca { Teste = true };
    b.Ligar();
    b.Mostrar(args.Length >= 2 ? args[1] : "");
    Thread.Sleep(args.Length >= 3 && int.TryParse(args[2], out var seg) ? seg * 1000 : 6000);
    b.Desligar();
    return 0;
}
if (args.Length >= 1 && args[0] == "--demo")
    return new Troca { Demo = args.Length >= 2 ? args[1] : "Fileira" }.Run();

// Um ajudante só por vez.
using var unico = new Mutex(true, @"Local\Aurora-Ajudante", out bool primeiro);
if (!primeiro) return 0;
return new Troca().Run();
