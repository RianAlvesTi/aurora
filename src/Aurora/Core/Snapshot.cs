using System.IO;
using System.Text.Json;
using Microsoft.Win32;

namespace Aurora.Core;

/// <summary>Uma configuração guardada: onde fica, se existia e qual era o valor.</summary>
public sealed record RegEntry(string Path, string Name, bool Exists, string Kind, string? Data);

/// <summary>
/// "Foto" de como o Windows estava antes do Aurora mexer pela primeira vez.
/// É criada uma única vez e usada pelo botão "Desfazer tudo".
/// </summary>
public sealed class Snapshot
{
    public DateTime Created { get; set; }
    public List<RegEntry> Registry { get; set; } = [];
    public bool DropShadow { get; set; }
    public string Wallpaper { get; set; } = "";
    public string? WallpaperBackup { get; set; }
    /// <summary>Visual da barra no Windhawk antes do Aurora ("" ou null = barra normal).</summary>
    public string? WindhawkTheme { get; set; }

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
    ];

    public static string DataDir { get; } =
        System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Aurora");

    static string FilePath => System.IO.Path.Combine(DataDir, "como-era-antes.json");

    static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    /// <summary>Guarda a foto só se ainda não existir (nunca sobrescreve a original).</summary>
    public static Snapshot EnsureCaptured()
    {
        if (File.Exists(FilePath))
        {
            var saved = JsonSerializer.Deserialize<Snapshot>(File.ReadAllText(FilePath));
            if (saved != null) return saved;
        }

        Directory.CreateDirectory(DataDir);
        var snap = new Snapshot
        {
            Created = DateTime.Now,
            DropShadow = Native.GetDropShadow(),
            Wallpaper = Native.GetWallpaper(),
            WindhawkTheme = Core.Windhawk.CurrentTheme,
        };

        foreach (var (path, name) in Tracked)
        {
            var kind = Reg.Kind(path, name);
            if (kind == null) { snap.Registry.Add(new RegEntry(path, name, false, "", null)); continue; }
            var value = Reg.Get(path, name);
            string? data = kind switch
            {
                RegistryValueKind.DWord => unchecked((uint)(int)value!).ToString(),
                RegistryValueKind.Binary => Convert.ToBase64String((byte[])value!),
                _ => value?.ToString(),
            };
            snap.Registry.Add(new RegEntry(path, name, true, kind.Value.ToString(), data));
        }

        // Cópia de segurança da imagem do papel de parede atual (caso o arquivo original seja apagado depois).
        try
        {
            var transcoded = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                @"Microsoft\Windows\Themes\TranscodedWallpaper");
            var source = File.Exists(snap.Wallpaper) ? snap.Wallpaper : transcoded;
            if (File.Exists(source))
            {
                var ext = System.IO.Path.GetExtension(source);
                var backup = System.IO.Path.Combine(DataDir, "papel-de-parede-original" + (ext == "" ? ".jpg" : ext));
                File.Copy(source, backup, true);
                snap.WallpaperBackup = backup;
            }
        }
        catch (IOException) { }

        File.WriteAllText(FilePath, JsonSerializer.Serialize(snap, Json));
        return snap;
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
                problems.Add($"{e.Name} (o Windows bloqueia essa mudança)");
            }
        }

        Native.SetDropShadow(DropShadow);

        var wall = File.Exists(Wallpaper) ? Wallpaper : WallpaperBackup;
        if (!string.IsNullOrEmpty(wall) && File.Exists(wall)) Native.SetWallpaper(wall);
        else if (!string.IsNullOrEmpty(Wallpaper)) problems.Add("papel de parede (a imagem original não existe mais)");

        SystemSettings.BroadcastAll();

        // Barra do Windhawk: volta ao visual de antes (normalmente a barra normal do Windows).
        var originalTheme = WindhawkTheme ?? "";
        if (Core.Windhawk.StylerInstalled && (Core.Windhawk.CurrentTheme ?? "") != originalTheme)
        {
            if (!Core.Windhawk.RequestTheme(originalTheme))
                problems.Add("aparência da barra (a permissão foi negada; clique em Desfazer tudo de novo)");
        }
        return problems;
    }
}
