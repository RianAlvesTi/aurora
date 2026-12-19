using System.IO;
using System.Text.Json;
using Microsoft.Win32;

namespace Aurora.Core;

/// <summary>Uma configuração guardada: onde fica, se existia e qual era o valor.</summary>
public sealed record RegEntry(string Path, string Name, bool Exists, string Kind, string? Data);

/// <summary>
/// "Foto" de como o Windows estava antes do Aurora mexer.
/// Cada configuração é fotografada uma única vez, na primeira vez que o Aurora passa a cuidar dela
/// (assim, recursos novos de versões futuras também entram no "Desfazer tudo"). Nunca é sobrescrita.
/// </summary>
public sealed class Snapshot
{
    public DateTime Created { get; set; }
    public List<RegEntry> Registry { get; set; } = [];
    public bool DropShadow { get; set; }
    public string Wallpaper { get; set; } = "";
    public string? WallpaperBackup { get; set; }
    /// <summary>Versão 0.1: visual da barra no Windhawk antes do Aurora.</summary>
    public string? WindhawkTheme { get; set; }
    /// <summary>Visual de cada extensão do Windhawk antes do Aurora ("" = normal).</summary>
    public Dictionary<string, string> WindhawkThemes { get; set; } = [];
    /// <summary>Versão 0.4: limpeza da Área de Trabalho (menu do botão direito e setinha dos atalhos).</summary>
    public bool LimpezaGuardada { get; set; }
    public bool MenuCompletoAntes { get; set; }
    public string? SetaAntes { get; set; }

    public static readonly (string Path, string Name)[] Tracked =
    [
        (Reg.Personalize, "AppsUseLightTheme"),
        (Reg.Personalize, "SystemUsesLightTheme"),
        (Reg.Personalize, "EnableTransparency"),
        (Reg.Personalize, "ColorPrevalence"),
        (Reg.Dwm, "AccentColor"),
        (Reg.Dwm, "ColorizationColor"),
        (Reg.Dwm, "ColorizationAfterglow"),
        (Reg.Dwm, "ColorPrevalence"),
        (Reg.Accent, "AccentPalette"),
        (Reg.Accent, "AccentColorMenu"),
        (Reg.Accent, "StartColorMenu"),
        (Reg.Desktop, "AutoColorization"),
        (Reg.Desktop, "WallpaperStyle"),
        (Reg.Desktop, "TileWallpaper"),
        (Reg.Advanced, "TaskbarAl"),
        (Reg.Advanced, "ShowTaskViewButton"),
        (Reg.Advanced, "TaskbarDa"),
        (Reg.Search, "SearchboxTaskbarMode"),
        (Reg.VisualEffects, "VisualFXSetting"),
        // Versão 0.2: Menu Iniciar
        (Reg.Advanced, "Start_Layout"),
        (Reg.Advanced, "Start_TrackProgs"),
        (Reg.Advanced, "Start_TrackDocs"),
        (Reg.Advanced, "Start_IrisRecommendations"),
        // Versão 0.2: cursores (o "" é o nome do conjunto)
        .. Cursors.Roles.Select(r => (Reg.CursorsKey, r)),
        (Reg.CursorsKey, ""),
        (Reg.CursorsKey, "Scheme Source"),
        (Reg.CursorsKey, "CursorBaseSize"),
        // Versão 0.4: ícones da Área de Trabalho
        (Reg.Advanced, "HideIcons"),
        // Versão 0.4: sons
        .. Sons.Rastreados,
    ];

    public static string DataDir { get; } =
        System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Aurora");

    /// <summary>
    /// Quando o Aurora é aberto de dentro de outro app (por exemplo, o app do Claude), o Windows pode guardar
    /// os arquivos dele numa área isolada desse app, que o Explorador não enxerga. Ao abrir normalmente,
    /// trazemos de volta o que faltar. Nunca apaga nem substitui nada. Devolve quantos arquivos trouxe.
    /// </summary>
    public static int RecoverIsolatedData()
    {
        int copied = 0;
        try
        {
            var packages = System.IO.Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Packages");
            if (!Directory.Exists(packages)) return 0;
            foreach (var pkg in Directory.EnumerateDirectories(packages))
            {
                var src = System.IO.Path.Combine(pkg, "LocalCache", "Local", "Aurora");
                if (!Directory.Exists(src)) continue;
                foreach (var file in Directory.EnumerateFiles(src, "*", SearchOption.AllDirectories))
                {
                    var dest = System.IO.Path.Combine(DataDir, System.IO.Path.GetRelativePath(src, file));
                    if (File.Exists(dest)) continue;
                    Directory.CreateDirectory(System.IO.Path.GetDirectoryName(dest)!);
                    File.Copy(file, dest);
                    copied++;
                }
            }
        }
        catch (Exception) { }
        return copied;
    }

    static string FilePath => System.IO.Path.Combine(DataDir, "como-era-antes.json");

    static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    public static Snapshot EnsureCaptured()
    {
        Snapshot? snap = null;
        if (File.Exists(FilePath)) snap = JsonSerializer.Deserialize<Snapshot>(File.ReadAllText(FilePath));
        bool changed = false;

        if (snap == null)
        {
            Directory.CreateDirectory(DataDir);
            snap = new Snapshot
            {
                Created = DateTime.Now,
                DropShadow = Native.GetDropShadow(),
                Wallpaper = Native.GetWallpaper(),
            };
            snap.BackupWallpaper();
            changed = true;
        }

        // Fotografa o que ainda não estava na foto (configurações novas desta versão).
        foreach (var (path, name) in Tracked)
        {
            if (snap.Registry.Any(e => e.Path == path && e.Name == name)) continue;
            snap.Registry.Add(Capture(path, name));
            changed = true;
        }

        // Windhawk: a versão 0.1 guardava só a barra.
        if (snap.WindhawkTheme != null && !snap.WindhawkThemes.ContainsKey(Windhawk.TaskbarMod))
        {
            snap.WindhawkThemes[Windhawk.TaskbarMod] = snap.WindhawkTheme;
            changed = true;
        }
        foreach (var mod in Windhawk.Mods)
        {
            if (snap.WindhawkThemes.ContainsKey(mod) || !Windhawk.ModInstalled(mod)) continue;
            snap.WindhawkThemes[mod] = Windhawk.CurrentTheme(mod) ?? "";
            changed = true;
        }

        if (!snap.LimpezaGuardada)
        {
            snap.LimpezaGuardada = true;
            snap.MenuCompletoAntes = Limpeza.MenuCompleto;
            snap.SetaAntes = Limpeza.Seta;
            changed = true;
        }

        if (changed) File.WriteAllText(FilePath, JsonSerializer.Serialize(snap, Json));
        return snap;
    }

    static RegEntry Capture(string path, string name)
    {
        var kind = Reg.Kind(path, name);
        if (kind == null) return new RegEntry(path, name, false, "", null);
        var value = Reg.Get(path, name);
        string? data = kind switch
        {
            RegistryValueKind.DWord => unchecked((uint)(int)value!).ToString(),
            RegistryValueKind.Binary => Convert.ToBase64String((byte[])value!),
            _ => value?.ToString(),
        };
        return new RegEntry(path, name, true, kind.Value.ToString(), data);
    }

    /// <summary>Cópia de segurança da imagem do papel de parede (caso o arquivo original seja apagado depois).</summary>
    void BackupWallpaper()
    {
        try
        {
            var transcoded = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                @"Microsoft\Windows\Themes\TranscodedWallpaper");
            var source = File.Exists(Wallpaper) ? Wallpaper : transcoded;
            if (!File.Exists(source)) return;
            var ext = System.IO.Path.GetExtension(source);
            var backup = System.IO.Path.Combine(DataDir, "papel-de-parede-original" + (ext == "" ? ".jpg" : ext));
            File.Copy(source, backup, true);
            WallpaperBackup = backup;
        }
        catch (IOException) { }
    }

    /// <summary>Volta tudo exatamente como estava. Devolve a lista do que não deu para voltar.</summary>
    public List<string> Restore()
    {
        var problems = new List<string>();
        foreach (var e in Registry)
        {
            try
            {
                if (!e.Exists) { Reg.Delete(e.Path, e.Name); continue; }
                var kind = Enum.Parse<RegistryValueKind>(e.Kind);
                object value = kind switch
                {
                    RegistryValueKind.DWord => unchecked((int)uint.Parse(e.Data!)),
                    RegistryValueKind.Binary => Convert.FromBase64String(e.Data!),
                    _ => e.Data ?? "",
                };
                Reg.Set(e.Path, e.Name, value, kind);
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException)
            {
                // Só é problema se o valor atual for diferente do original.
                if (!Equals(Capture(e.Path, e.Name), e)) problems.Add($"{e.Name} (o Windows bloqueia essa mudança)");
            }
        }

        Native.SetDropShadow(DropShadow);
        Native.ReloadCursors();
        var tamanho = Registry.FirstOrDefault(e => e.Path == Reg.CursorsKey && e.Name == "CursorBaseSize");
        Native.SetCursorSize(tamanho is { Exists: true, Data: not null } ? (int)uint.Parse(tamanho.Data) : 32);

        var wall = File.Exists(Wallpaper) ? Wallpaper : WallpaperBackup;
        if (!string.IsNullOrEmpty(wall) && File.Exists(wall)) Native.SetWallpaper(wall);
        else if (!string.IsNullOrEmpty(Wallpaper)) problems.Add("papel de parede (a imagem original não existe mais)");

        SystemSettings.BroadcastAll();

        problems.AddRange(FolderIcons.RestoreAll());
        problems.AddRange(Limpeza.Restore(this));
        if (Ajudante.RestoreOriginal() is { } ajudante) problems.Add(ajudante);

        // Windhawk: volta cada extensão ao visual de antes (normalmente o normal do Windows).
        var voltar = new Dictionary<string, string>();
        foreach (var mod in Windhawk.Mods)
        {
            if (!Windhawk.ModInstalled(mod)) continue;
            var original = WindhawkThemes.GetValueOrDefault(mod, "");
            if ((Windhawk.CurrentTheme(mod) ?? "") != original) voltar[mod] = original;
        }
        if (voltar.Count > 0 && !Windhawk.RequestThemes(voltar))
            problems.Add("visual da barra/Iniciar (a permissão foi negada; clique em Desfazer tudo de novo)");

        return problems;
    }
}
