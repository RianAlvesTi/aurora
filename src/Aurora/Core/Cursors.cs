using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace Aurora.Core;

/// <summary>Um conjunto de cursores: nome e o arquivo de cada situação (seta, mão, carregando...).</summary>
public sealed record CursorSet(string Name, string? Folder, IReadOnlyDictionary<string, string> Files)
{
    public string Preview => Files.GetValueOrDefault("Arrow", "");
    public override string ToString() => Name;

    /// <summary>O cursor que a pessoa já usava e que não é de nenhuma pasta da Aurora. Esquema e Origem = como o Windows chama ele.</summary>
    public bool DaPessoa { get; init; }
    public string Esquema { get; init; } = "";
    public uint Origem { get; init; }

    // Cada conjunto só é igual a ele mesmo. Sem isto, a comparação automática do record inclui os desenhos, que só são feitos
    // quando o item aparece na tela: o item "mudava" depois de entrar na lista, e a lista perdia a escolha da pessoa.
    public bool Equals(CursorSet? outro) => ReferenceEquals(this, outro);
    public override int GetHashCode() => RuntimeHelpers.GetHashCode(this);

    /// <summary>Desenhos para a lista: a seta, a mão e a de mover.</summary>
    public IReadOnlyList<ImageSource> Desenhos => _desenhos ??=
        [.. new[] { "Arrow", "Hand", "SizeAll" }.Select(r => Desenho(Files.GetValueOrDefault(r, ""))).OfType<ImageSource>()];
    IReadOnlyList<ImageSource>? _desenhos;

    static ImageSource? Desenho(string arquivo)
    {
        arquivo = Environment.ExpandEnvironmentVariables(arquivo);
        if (!File.Exists(arquivo)) return null;
        var h = LoadImage(0, arquivo, 2 /* cursor */, 48, 48, 0x10 /* do arquivo */);
        if (h == 0) return null;
        try
        {
            var img = Imaging.CreateBitmapSourceFromHIcon(h, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            img.Freeze();
            return img;
        }
        catch (Exception) { return null; }
        finally { DestroyCursor(h); }
    }

    [DllImport("user32.dll", EntryPoint = "LoadImageW", CharSet = CharSet.Unicode)]
    static extern nint LoadImage(nint inst, string nome, uint tipo, int w, int h, uint opcoes);
    [DllImport("user32.dll")]
    static extern bool DestroyCursor(nint h);
}

/// <summary>Cursores do mouse pelo jeito oficial: as mesmas opções da tela "Propriedades do Mouse".</summary>
public static class Cursors
{
    /// <summary>As situações que o Windows usa, na mesma ordem da tela de propriedades do mouse.</summary>
    public static readonly string[] Roles =
    [
        "Arrow", "Help", "AppStarting", "Wait", "Crosshair", "IBeam", "NWPen", "No",
        "SizeNS", "SizeWE", "SizeNWSE", "SizeNESW", "SizeAll", "UpArrow", "Hand", "Pin", "Person",
    ];

    static readonly Dictionary<string, string> WindowsFiles = new()
    {
        ["Arrow"] = "aero_arrow.cur", ["Help"] = "aero_helpsel.cur", ["AppStarting"] = "aero_working.ani",
        ["Wait"] = "aero_busy.ani", ["Crosshair"] = "", ["IBeam"] = "", ["NWPen"] = "aero_pen.cur",
        ["No"] = "aero_unavail.cur", ["SizeNS"] = "aero_ns.cur", ["SizeWE"] = "aero_ew.cur",
        ["SizeNWSE"] = "aero_nwse.cur", ["SizeNESW"] = "aero_nesw.cur", ["SizeAll"] = "aero_move.cur",
        ["UpArrow"] = "aero_up.cur", ["Hand"] = "aero_link.cur", ["Pin"] = "aero_pin.cur", ["Person"] = "aero_person.cur",
    };

    public const string WindowsName = "Padrão do Windows";

    /// <summary>Pasta onde a Aurora procura conjuntos de cursores (uma subpasta por conjunto).</summary>
    public static string UserFolder { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "ICONS", "cursors");

    /// <summary>Cursores que vêm com a Aurora: os dela, desenhados do zero, e cópias do "Purple Glowing" (domínio público) em outras cores.</summary>
    public static string AuroraFolder { get; } = Path.Combine(AppContext.BaseDirectory, "Cursores");

    public static List<CursorSet> List()
    {
        var sysDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Cursors");
        var list = new List<CursorSet>
        {
            new(WindowsName, null, WindowsFiles.ToDictionary(kv => kv.Key,
                kv => kv.Value == "" ? "" : @"%SystemRoot%\cursors\" + kv.Value)),
        };
        foreach (var pasta in new[] { AuroraFolder, UserFolder })
        {
            if (!Directory.Exists(pasta)) continue;
            foreach (var dir in Directory.GetDirectories(pasta).Order())
            {
                var set = FromFolder(dir);
                if (set != null && !list.Any(s => s.Name.Equals(set.Name, StringComparison.OrdinalIgnoreCase))) list.Add(set);
            }
        }
        return list;
    }

    /// <summary>Lê um conjunto de uma pasta: usa o arquivo .crs ou .inf se houver; senão, adivinha pelo nome.</summary>
    static CursorSet? FromFolder(string dir)
    {
        var files = Directory.GetFiles(dir).Where(f => f.EndsWith(".cur", StringComparison.OrdinalIgnoreCase)
                                                    || f.EndsWith(".ani", StringComparison.OrdinalIgnoreCase)).ToList();
        if (files.Count == 0) return null;
        var map = new Dictionary<string, string>();

        // Formato .crs: [Arrow] / Path=arquivo
        var crs = Directory.GetFiles(dir, "*.crs").FirstOrDefault();
        if (crs != null)
        {
            string? role = null;
            foreach (var raw in File.ReadAllLines(crs))
            {
                var line = raw.Trim();
                if (line.StartsWith('[') && line.EndsWith(']')) role = line[1..^1];
                else if (role != null && Roles.Contains(role) && line.StartsWith("Path=", StringComparison.OrdinalIgnoreCase))
                {
                    var f = Path.Combine(dir, line[5..].Trim());
                    if (File.Exists(f)) map[role] = f;
                }
            }
        }

        // Adivinha pelo nome do arquivo para o que faltar.
        (string Role, string[] Words)[] guesses =
        [
            ("Help", ["help", "ajuda"]), ("AppStarting", ["working", "wib", "background", "appstart"]),
            ("Wait", ["busy", "wait", "ocupado"]), ("Crosshair", ["cross", "precision", "presel"]),
            ("IBeam", ["text", "ibeam", "beam"]), ("NWPen", ["pen", "handwriting"]), ("No", ["unavail", "no.", "nao"]),
            ("SizeNS", ["vertical", "_ns"]), ("SizeWE", ["horizontal", "_ew"]), ("SizeNWSE", ["diagonal1", "nwse", "dgn1"]),
            ("SizeNESW", ["diagonal2", "nesw", "dgn2"]), ("SizeAll", ["move", "sizeall"]), ("UpArrow", ["alt", "up"]),
            ("Hand", ["link", "hand"]), ("Pin", ["location", "pin"]), ("Person", ["person"]),
        ];
        foreach (var (role, words) in guesses)
        {
            if (map.ContainsKey(role)) continue;
            var hit = files.FirstOrDefault(f => words.Any(w => Path.GetFileName(f).Contains(w, StringComparison.OrdinalIgnoreCase)));
            if (hit != null) map[role] = hit;
        }
        if (!map.ContainsKey("Arrow"))
            map["Arrow"] = files.FirstOrDefault(f => !map.ContainsValue(f)) ?? files[0];

        return new CursorSet(Path.GetFileName(dir), dir, map);
    }

    public static string CurrentName() => Reg.Get(Reg.CursorsKey, "") as string is { Length: > 0 } n ? n : WindowsName;

    static string Arquivo(string role) => Environment.ExpandEnvironmentVariables(Reg.Get(Reg.CursorsKey, role) as string ?? "");

    /// <summary>
    /// Este conjunto é o que está ligado agora? O padrão do Windows e o da pessoa são reconhecidos pelos arquivos: o nome
    /// guardado pode ser vazio, um código do Windows ("@main.cpl,-1020") ou o de um conjunto que a Aurora não conhece.
    /// </summary>
    public static bool EmUso(CursorSet set)
    {
        if (set.Folder != null) return set.Name.Equals(CurrentName(), StringComparison.OrdinalIgnoreCase);
        return Roles.All(r =>
        {
            string agora = Arquivo(r), dele = Environment.ExpandEnvironmentVariables(set.Files.GetValueOrDefault(r, ""));
            return agora.Equals(dele, StringComparison.OrdinalIgnoreCase) || agora == "" && !set.DaPessoa;
        });
    }

    /// <summary>A lista e o que está em uso. Se ele não é de nenhuma pasta, entra no começo da lista, para não ser trocado sem querer.</summary>
    public static (List<CursorSet> Lista, CursorSet Atual) ListaComAtual()
    {
        var lista = List();
        if (lista.FirstOrDefault(EmUso) is { } atual) return (lista, atual);
        var nome = Reg.Get(Reg.CursorsKey, "") as string ?? "";
        atual = new CursorSet(nome == "" || nome.StartsWith('@') ? "Seu cursor de agora" : $"{nome} (o seu de agora)", null,
            Roles.ToDictionary(r => r, r => Reg.Get(Reg.CursorsKey, r) as string ?? ""))
            { DaPessoa = true, Esquema = nome, Origem = Reg.GetDword(Reg.CursorsKey, "Scheme Source") ?? 0 };
        lista.Insert(0, atual);
        return (lista, atual);
    }

    public static int CurrentSize() => (int)(Reg.GetDword(Reg.CursorsKey, "CursorBaseSize") ?? 32);

    public static void Apply(CursorSet set, int size)
    {
        foreach (var role in Roles)
        {
            var file = set.Files.GetValueOrDefault(role, "");
            Reg.Set(Reg.CursorsKey, role, file, file.Contains('%') ? RegistryValueKind.ExpandString : RegistryValueKind.String);
        }
        Reg.Set(Reg.CursorsKey, "", set.DaPessoa ? set.Esquema : set.Folder == null ? "" : set.Name, RegistryValueKind.String);
        Reg.SetDword(Reg.CursorsKey, "Scheme Source", set.DaPessoa ? set.Origem : set.Folder == null ? 2u : 1u);
        Native.ReloadCursors();
        Native.SetCursorSize(size); // depois de reler, senão o Windows volta ao tamanho antigo
    }
}
