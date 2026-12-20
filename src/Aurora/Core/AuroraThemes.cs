using System.IO;
using System.Text.Json;
using Microsoft.Win32;

namespace Aurora.Core;

/// <summary>
/// Temas próprios da Aurora para a barra (pasta Temas\Barra) e para o Menu Iniciar (pasta Temas\Iniciar),
/// um .json por tema. Por baixo continuam sendo as extensões "Windows 11 Taskbar Styler" e "Windows 11 Start
/// Menu Styler" do Windhawk que desenham: o tema só escolhe um visual base delas e acrescenta estilos.
/// Para quem quiser criar um, ver o LEIA-ME.md de cada pasta.
/// </summary>
public static class AuroraThemes
{
    public const string Prefix = "Aurora_";
    /// <summary>Valor gravado nas configurações da extensão para lembrar qual tema da Aurora está ligado.</summary>
    public const string Marker = "auroraTema";

    static string Folder(string mod) =>
        Path.Combine(AppContext.BaseDirectory, "Temas", mod == Windhawk.StartMod ? "Iniciar" : "Barra");

    public sealed record Rule(string Alvo, string[] Estilos);

    public sealed record Theme(string Nome, string Descricao, string Base, bool ClicarAtraves,
        string[]? Constantes, Rule[]? Estilos, string[]? Recursos)
    {
        public string Key { get; init; } = "";
        /// <summary>Nome do jogo que inspirou o tema (vazio nos outros): separa os grupos da lista.</summary>
        public string? Jogo { get; init; }
        /// <summary>Cores da miniatura na lista. Barra: barra, botão, botão em uso e borda. Iniciar: painel, pesquisa, detalhe e borda.</summary>
        public string[]? Cores { get; init; }
        /// <summary>Só no Iniciar: "linha" ou "aurora", o brilho que a miniatura mostra.</summary>
        public string? Brilho { get; init; }
    }

    static readonly JsonSerializerOptions Json = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    public static bool IsAurora(string key) =>
        key.StartsWith(Prefix) && key.Length <= 60 && key.All(c => char.IsAsciiLetterOrDigit(c) || c == '_');

    public static List<Theme> List(string mod)
    {
        if (!Directory.Exists(Folder(mod))) return [];
        return Directory.EnumerateFiles(Folder(mod), Prefix + "*.json")
            .Select(f => Load(mod, Path.GetFileNameWithoutExtension(f)))
            .OfType<Theme>()
            .OrderBy(t => t.Nome)
            .ToList();
    }

    public static Theme? Load(string mod, string key)
    {
        if (!IsAurora(key)) return null;
        var file = Path.Combine(Folder(mod), key + ".json");
        if (!File.Exists(file)) return null;
        try
        {
            var t = JsonSerializer.Deserialize<Theme>(File.ReadAllText(file), Json);
            if (t == null || string.IsNullOrWhiteSpace(t.Nome)) return null;
            var baseTheme = t.Base ?? "";
            if (baseTheme != "" && (!Windhawk.IsValidName(baseTheme) || IsAurora(baseTheme))) return null;
            return t with { Key = key, Base = baseTheme };
        }
        catch (Exception) { return null; } // arquivo com erro: o tema só não aparece
    }

    // ------------------------------------------------------------------ gravação (só com permissão de administrador)

    static readonly string[] CustomPrefixes = ["styleConstants[", "controlStyles[", "themeResourceVariables["];
    const string ClickThrough = "clickThroughTaskbar";

    static bool IsCustom(string name) => name == ClickThrough || CustomPrefixes.Any(name.StartsWith);

    static string BackupFile(string mod) => Path.Combine(Snapshot.DataDir, $"windhawk-{mod}-antes.json");

    /// <summary>Liga um tema da Aurora. Na primeira vez guarda os estilos que a pessoa já tinha, para poder voltar.</summary>
    public static void Write(RegistryKey settings, string mod, Theme t)
    {
        if (settings.GetValue(Marker) == null) SaveBackup(settings, mod);
        ClearCustom(settings);

        WriteList(settings, "styleConstants", t.Constantes);
        WriteList(settings, "themeResourceVariables", t.Recursos);
        var rules = t.Estilos ?? [];
        if (rules.Length == 0) rules = [new Rule("", [""])];
        for (int i = 0; i < rules.Length; i++)
        {
            settings.SetValue($"controlStyles[{i}].target", rules[i].Alvo ?? "", RegistryValueKind.String);
            var styles = rules[i].Estilos is { Length: > 0 } s ? s : [""];
            for (int j = 0; j < styles.Length; j++)
                settings.SetValue($"controlStyles[{i}].styles[{j}]", styles[j] ?? "", RegistryValueKind.String);
        }
        if (mod == Windhawk.TaskbarMod) settings.SetValue(ClickThrough, t.ClicarAtraves ? 1 : 0, RegistryValueKind.DWord);
        settings.SetValue("theme", t.Base, RegistryValueKind.String);
        settings.SetValue(Marker, t.Key, RegistryValueKind.String);
    }

    /// <summary>Se um tema da Aurora estava ligado, devolve os estilos que a pessoa tinha antes.</summary>
    public static void Remove(RegistryKey settings, string mod)
    {
        if (settings.GetValue(Marker) == null) return;
        ClearCustom(settings);
        var file = BackupFile(mod);
        Dictionary<string, JsonElement>? saved = null;
        try { if (File.Exists(file)) saved = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(File.ReadAllText(file)); }
        catch (Exception) { }
        if (saved != null)
        {
            foreach (var (name, v) in saved)
            {
                if (!IsCustom(name)) continue;
                if (v.ValueKind == JsonValueKind.Number) settings.SetValue(name, v.GetInt32(), RegistryValueKind.DWord);
                else settings.SetValue(name, v.GetString() ?? "", RegistryValueKind.String);
            }
        }
        else
        {
            WriteList(settings, "styleConstants", null);
            WriteList(settings, "themeResourceVariables", null);
            settings.SetValue("controlStyles[0].target", "", RegistryValueKind.String);
            settings.SetValue("controlStyles[0].styles[0]", "", RegistryValueKind.String);
            if (mod == Windhawk.TaskbarMod) settings.SetValue(ClickThrough, 0, RegistryValueKind.DWord);
        }
        settings.DeleteValue(Marker, false);
        try { File.Delete(file); } catch (Exception) { }
    }

    static void SaveBackup(RegistryKey settings, string mod)
    {
        var saved = new Dictionary<string, object>();
        foreach (var name in settings.GetValueNames().Where(IsCustom))
            if (settings.GetValue(name) is { } v and (string or int)) saved[name] = v;
        Directory.CreateDirectory(Snapshot.DataDir);
        File.WriteAllText(BackupFile(mod), JsonSerializer.Serialize(saved));
    }

    static void ClearCustom(RegistryKey settings)
    {
        foreach (var name in settings.GetValueNames().Where(IsCustom)) settings.DeleteValue(name, false);
    }

    static void WriteList(RegistryKey settings, string name, string[]? values)
    {
        var list = values is { Length: > 0 } ? values : [""];
        for (int i = 0; i < list.Length; i++) settings.SetValue($"{name}[{i}]", list[i] ?? "", RegistryValueKind.String);
    }
}
