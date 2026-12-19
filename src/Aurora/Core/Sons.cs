using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace Aurora.Core;

/// <summary>
/// Sons do Aurora: sinos suaves compostos para o projeto (scripts/sons/compor-sons.py), no lugar de alguns
/// sons do Windows. Só troca a escolha do usuário (HKCU); "Voltar" e "Desfazer tudo" devolvem os de antes.
/// </summary>
public static class Sons
{
    public sealed record Som(string Arquivo, string Nome, string[] Eventos);

    public static readonly Som[] Todos =
    [
        new("notificacao", "Notificação", ["Notification.Default", "SystemNotification"]),
        new("mensagem", "Mensagem e e-mail", ["Notification.IM", "MailBeep"]),
        new("padrao", "Toque padrão", [".Default"]),
        new("informacao", "Informação", ["SystemAsterisk"]),
        new("aviso", "Aviso", ["SystemExclamation"]),
        new("erro", "Erro", ["SystemHand"]),
        new("conectado", "Aparelho conectado", ["DeviceConnect"]),
        new("desconectado", "Aparelho desconectado", ["DeviceDisconnect"]),
    ];

    const string Esquemas = @"AppEvents\Schemes";
    static string Chave(string evento) => $@"AppEvents\Schemes\Apps\.Default\{evento}\.Current";

    /// <summary>Tudo o que esta parte muda (para a "foto" de antes do Aurora).</summary>
    public static IEnumerable<(string Path, string Name)> Rastreados =>
        Todos.SelectMany(s => s.Eventos).Select(e => (Chave(e), "")).Append((Esquemas, ""));

    static string Origem => Path.Combine(AppContext.BaseDirectory, "Assets", "Sons");
    static string Destino => Path.Combine(Snapshot.DataDir, "Sons");

    public static bool Disponiveis => Todos.All(s => File.Exists(Path.Combine(Origem, s.Arquivo + ".wav")));

    public static bool Ativos =>
        Todos.All(s => s.Eventos.All(e => Reg.Get(Chave(e), "") is string v
            && v.Equals(Path.Combine(Destino, s.Arquivo + ".wav"), StringComparison.OrdinalIgnoreCase)));

    /// <summary>Copia os sons para a pasta do Aurora (não somem se o programa mudar de pasta) e liga.</summary>
    public static void Usar()
    {
        Directory.CreateDirectory(Destino);
        foreach (var s in Todos)
        {
            var arq = Path.Combine(Destino, s.Arquivo + ".wav");
            File.Copy(Path.Combine(Origem, s.Arquivo + ".wav"), arq, true);
            foreach (var e in s.Eventos) Reg.Set(Chave(e), "", arq, RegistryValueKind.String);
        }
        Reg.Set(Esquemas, "", ".Current", RegistryValueKind.String); // "esquema modificado", como faz o Painel de Controle
    }

    /// <summary>Volta só os sons ao que eram antes do Aurora.</summary>
    public static void Voltar(Snapshot snap)
    {
        foreach (var (path, name) in Rastreados)
        {
            var antes = snap.Registry.FirstOrDefault(e => e.Path == path && e.Name == name);
            if (antes == null) continue;
            if (!antes.Exists) Reg.Delete(path, name);
            else Reg.Set(path, name, antes.Data ?? "", Enum.Parse<RegistryValueKind>(antes.Kind));
        }
    }

    public static void Ouvir(Som s)
    {
        var arq = Path.Combine(Origem, s.Arquivo + ".wav");
        if (File.Exists(arq)) PlaySoundW(arq, 0, 0x00020000 /*SND_FILENAME*/ | 0x0001 /*SND_ASYNC*/ | 0x0002 /*SND_NODEFAULT*/);
    }

    [DllImport("winmm.dll", CharSet = CharSet.Unicode)] static extern bool PlaySoundW(string sound, nint mod, uint flags);
}
