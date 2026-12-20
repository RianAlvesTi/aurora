using System.IO;
using System.Text.Json;
using System.Windows.Media;

namespace Aurora.Core;

/// <summary>
/// "Meu visual" num arquivo .aurora (texto simples): dá para guardar e mandar para um amigo.
/// Só leva escolhas (cores, nomes de temas, estilo do Alt+Tab), nunca caminhos de arquivos do seu PC.
/// </summary>
public static class Visuais
{
    public const string Extensao = ".aurora";

    public sealed class Arquivo
    {
        public int Versao { get; set; } = 1;
        public string Nome { get; set; } = "Meu visual";
        public bool Escuro { get; set; }
        public string Destaque { get; set; } = "#8B78D0";
        public bool Transparencia { get; set; } = true;
        public bool CorNaBarra { get; set; }
        public bool IconesEsquerda { get; set; }
        public string? Barra { get; set; }
        public string? Iniciar { get; set; }
        public string? Cursor { get; set; }
        public int? TamanhoCursor { get; set; }
        public string? AltTab { get; set; }
        public string? AltTabFundo { get; set; }
        /// <summary>5 cores do papel de parede em degradê (ou nenhuma: mantém o papel de parede).</summary>
        public string[]? Degrade { get; set; }
        public bool? Sombras { get; set; }
        /// <summary>Só em "Meus visuais": a imagem guardada na pasta do próprio visual e a aurora animada. Num arquivo de amigo são ignorados.</summary>
        public string? Papel { get; set; }
        public bool? PapelAnimado { get; set; }
    }

    static readonly JsonSerializerOptions Json = new() { WriteIndented = true, PropertyNameCaseInsensitive = true };

    public static void Salvar(string arquivo, Arquivo v) => File.WriteAllText(arquivo, JsonSerializer.Serialize(v, Json));

    /// <summary>O conteúdo de um arquivo .aurora, sem conferir os valores.</summary>
    public static Arquivo? Ler(string arquivo)
    {
        if (!File.Exists(arquivo) || new FileInfo(arquivo).Length > 64 * 1024) return null; // um visual é pequeno
        return JsonSerializer.Deserialize<Arquivo>(File.ReadAllText(arquivo), Json);
    }

    /// <summary>Tira de um nome o que não pode ir num nome de arquivo.</summary>
    public static string NomeDeArquivo(string nome)
    {
        var ruins = Path.GetInvalidFileNameChars();
        var limpo = new string(nome.Select(c => ruins.Contains(c) ? '-' : c).ToArray()).Trim(' ', '.');
        return limpo.Length > 0 ? limpo : "Visual";
    }

    static string Hex(Color c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}";

    public static string[] Cores(Color[] cs) => cs.Select(Hex).ToArray();

    static Color? Cor(string? s)
    {
        if (s is not { Length: 7 } || s[0] != '#' || !uint.TryParse(s[1..], System.Globalization.NumberStyles.HexNumber, null, out var v)) return null;
        return Color.FromRgb((byte)(v >> 16), (byte)(v >> 8), (byte)v);
    }

    /// <summary>Lê um arquivo e devolve como "visual pronto". Ignora o que estiver errado ou estranho.</summary>
    public static Preset? Abrir(string arquivo, bool meu = false)
    {
        try
        {
            var v = Ler(arquivo);
            if (v == null || Cor(v.Destaque) is not { } destaque) return null;
            string? Tema(string? t) => t == null ? null : t == "" || Windhawk.IsValidName(t) ? t : null;
            var degrade = v.Degrade?.Select(Cor).ToArray();
            bool temDegrade = degrade is { Length: 5 } && degrade.All(c => c != null);
            var nome = string.IsNullOrWhiteSpace(v.Nome) ? Path.GetFileNameWithoutExtension(arquivo) : v.Nome.Trim();
            if (nome.Length > 40) nome = nome[..40];
            return new Preset(nome, "Visual do arquivo " + Path.GetFileName(arquivo), v.Escuro, destaque, v.Transparencia,
                v.IconesEsquerda, temDegrade ? degrade!.Select(c => c!.Value).ToArray() : [])
            {
                Barra = Tema(v.Barra),
                Iniciar = Tema(v.Iniciar),
                AltTabEstilo = v.AltTab != null && AltTab.Styles.Contains(v.AltTab) ? v.AltTab : null,
                AltTabFundo = v.AltTabFundo != null && AltTab.Fundos.Any(f => f.Key == v.AltTabFundo) ? v.AltTabFundo : null,
                AccentOnTaskbar = v.CorNaBarra,
                Cursor = v.Cursor,
                CursorSize = v.TamanhoCursor is >= 32 and <= 96 ? v.TamanhoCursor : null,
                FromFile = true,
                Sombras = v.Sombras ?? true,
                PapelAnimado = meu ? v.PapelAnimado : null,
                Imagem = meu ? PapelGuardado(arquivo, v.Papel) : null,
            };
        }
        catch (Exception) { return null; }
    }

    /// <summary>A imagem tem de estar na mesma pasta do visual (só o nome do arquivo, nunca um caminho).</summary>
    static string? PapelGuardado(string arquivo, string? nome)
    {
        if (string.IsNullOrEmpty(nome) || Path.GetFileName(nome) != nome) return null;
        var f = Path.Combine(Path.GetDirectoryName(arquivo)!, nome);
        return File.Exists(f) ? f : null;
    }
}
