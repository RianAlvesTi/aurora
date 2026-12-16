using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;

namespace Aurora.Core;

/// <summary>
/// "Testar ao vivo": abre, com uma única permissão do Windows, um ajudante temporário que troca o
/// visual da barra/Iniciar no Windhawk a cada clique. O ajudante só aceita nomes de visual das duas
/// extensões conhecidas e se fecha sozinho quando o painel para o teste ou é fechado.
/// </summary>
public sealed class WindhawkPreview : IDisposable
{
    NamedPipeServerStream? _pipe;
    StreamWriter? _writer;

    public bool Running => _writer != null;

    /// <summary>Pede a permissão e espera o ajudante conectar. Devolve false se a pessoa disser "Não".</summary>
    public async Task<bool> StartAsync()
    {
        var name = "Aurora-previa-" + Guid.NewGuid().ToString("N");
        _pipe = new NamedPipeServerStream(name, PipeDirection.Out, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
        try
        {
            var psi = new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = true, Verb = "runas" };
            psi.ArgumentList.Add("--windhawk-previa");
            psi.ArgumentList.Add(name);
            Process.Start(psi);
        }
        catch (Win32Exception) { Dispose(); return false; }

        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        try { await _pipe.WaitForConnectionAsync(cts.Token); }
        catch (OperationCanceledException) { Dispose(); return false; }
        _writer = new StreamWriter(_pipe) { AutoFlush = true };
        return true;
    }

    public void Show(string mod, string theme)
    {
        if (_writer == null || !Windhawk.Mods.Contains(mod) || !Windhawk.IsValidName(theme)) return;
        try { _writer.WriteLine($"{mod}={theme}"); }
        catch (IOException) { Dispose(); }
    }

    public void Dispose()
    {
        try { _writer?.Dispose(); } catch (IOException) { }
        _pipe?.Dispose();
        _writer = null;
        _pipe = null;
    }

    /// <summary>Lado do ajudante (roda com permissão de administrador): lê pedidos até o painel fechar a ligação.</summary>
    public static int RunHelper(string pipeName)
    {
        if (!pipeName.StartsWith("Aurora-previa-") || pipeName.Length > 60) return 2;
        using var pipe = new NamedPipeClientStream(".", pipeName, PipeDirection.In);
        try { pipe.Connect(15_000); } catch (TimeoutException) { return 3; }
        using var reader = new StreamReader(pipe);
        while (reader.ReadLine() is { } line)
            Windhawk.ApplyElevated([line]);
        return 0;
    }
}
