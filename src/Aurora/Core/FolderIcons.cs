using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace Aurora.Core;

/// <summary>O que a Aurora mudou numa pasta, para poder desfazer.</summary>
public sealed class FolderIconChange
{
    public string Folder { get; set; } = "";
    public string Icon { get; set; } = "";
    /// <summary>Conteúdo do desktop.ini que já existia (null = não existia).</summary>
    public string? OldDesktopIni { get; set; }
    public int OldDesktopIniAttributes { get; set; }
    public int OldFolderAttributes { get; set; }
}

/// <summary>
/// Ícone de pasta pelo jeito oficial: o mesmo que "Propriedades → Personalizar → Alterar ícone".
/// O Windows guarda isso num arquivo escondido desktop.ini dentro da pasta.
/// </summary>
public static class FolderIcons
{
    static string LogPath => Path.Combine(Snapshot.DataDir, "icones-de-pastas.json");
    static string IconStore => Path.Combine(Snapshot.DataDir, "icones");
    static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    public static List<FolderIconChange> Changes()
    {
        if (!File.Exists(LogPath)) return [];
        return JsonSerializer.Deserialize<List<FolderIconChange>>(File.ReadAllText(LogPath)) ?? [];
    }

    static void Save(List<FolderIconChange> list)
    {
        Directory.CreateDirectory(Snapshot.DataDir);
        File.WriteAllText(LogPath, JsonSerializer.Serialize(list, Json));
    }

    /// <summary>Pastas do sistema e do Windows ficam de fora, por segurança.</summary>
    public static string? Refuse(string folder)
    {
        var full = Path.GetFullPath(folder).TrimEnd('\\');
        string[] blocked =
        [
            Environment.GetFolderPath(Environment.SpecialFolder.Windows),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        ];
        if (Path.GetPathRoot(full)?.TrimEnd('\\') == full) return "não dá para mudar o ícone de um disco inteiro";
        if (blocked.Any(b => b.Length > 0 && full.StartsWith(b, StringComparison.OrdinalIgnoreCase)))
            return "essa é uma pasta do sistema; a Aurora não mexe nela";
        return null;
    }

    public static void SetIcon(string folder, string icon)
    {
        folder = Path.GetFullPath(folder).TrimEnd('\\');
        var list = Changes();

        // Guarda como era só na primeira vez que a Aurora mexe nesta pasta.
        if (!list.Any(c => c.Folder.Equals(folder, StringComparison.OrdinalIgnoreCase)))
        {
            var ini = Path.Combine(folder, "desktop.ini");
            list.Add(new FolderIconChange
            {
                Folder = folder,
                OldDesktopIni = File.Exists(ini) ? File.ReadAllText(ini) : null,
                OldDesktopIniAttributes = File.Exists(ini) ? (int)File.GetAttributes(ini) : 0,
                OldFolderAttributes = (int)File.GetAttributes(folder),
            });
        }

        // O ícone fica guardado na pasta da Aurora, para não sumir se o arquivo de origem mudar de lugar.
        Directory.CreateDirectory(IconStore);
        var copy = Path.Combine(IconStore, Path.GetFileName(icon));
        if (!copy.Equals(icon, StringComparison.OrdinalIgnoreCase)) File.Copy(icon, copy, true);

        var s = new SHFOLDERCUSTOMSETTINGS
        {
            dwSize = (uint)Marshal.SizeOf<SHFOLDERCUSTOMSETTINGS>(),
            dwMask = FCSM_ICONFILE,
            pszIconFile = copy,
            iIconIndex = 0,
        };
        int hr = SHGetSetFolderCustomSettings(ref s, folder, FCS_FORCEWRITE);
        if (hr != 0) Marshal.ThrowExceptionForHR(hr);

        list.First(c => c.Folder.Equals(folder, StringComparison.OrdinalIgnoreCase)).Icon = copy;
        Save(list);
        Refresh(folder);
    }

    /// <summary>Tira o ícone de uma pasta, voltando ao que era antes da Aurora.</summary>
    public static string? Restore(string folder)
    {
        var list = Changes();
        var c = list.FirstOrDefault(x => x.Folder.Equals(folder, StringComparison.OrdinalIgnoreCase));
        if (c == null) return null;
        try
        {
            if (Directory.Exists(c.Folder))
            {
                var ini = Path.Combine(c.Folder, "desktop.ini");
                if (File.Exists(ini)) File.SetAttributes(ini, FileAttributes.Normal);
                if (c.OldDesktopIni == null) { if (File.Exists(ini)) File.Delete(ini); }
                else
                {
                    File.WriteAllText(ini, c.OldDesktopIni);
                    File.SetAttributes(ini, (FileAttributes)c.OldDesktopIniAttributes);
                }
                File.SetAttributes(c.Folder, (FileAttributes)c.OldFolderAttributes);
                Refresh(c.Folder);
            }
            list.Remove(c);
            Save(list);
            return null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return $"ícone da pasta {Path.GetFileName(c.Folder)} ({ex.Message})";
        }
    }

    public static List<string> RestoreAll()
    {
        var changes = Changes();
        var problems = changes.Select(c => Restore(c.Folder)).OfType<string>().ToList();
        if (changes.Count > 0) RefreshExplorerIcons();
        return problems;
    }

    static void Refresh(string folder)
    {
        const int SHCNE_UPDATEDIR = 0x00001000, SHCNE_UPDATEITEM = 0x00002000;
        const uint SHCNF_PATHW = 0x0005;
        SHChangeNotify(SHCNE_UPDATEITEM, SHCNF_PATHW, folder, null);
        SHChangeNotify(SHCNE_UPDATEDIR, SHCNF_PATHW, Path.GetDirectoryName(folder) ?? folder, null);
    }

    /// <summary>
    /// O Explorador guarda cópias antigas dos ícones e às vezes continua mostrando a pasta antiga.
    /// Isto pede ao Windows para redesenhar todos os ícones (o mesmo que acontece ao trocar o tema).
    /// </summary>
    public static void RefreshExplorerIcons()
    {
        const int SHCNE_ASSOCCHANGED = 0x08000000;
        const uint SHCNF_FLUSH = 0x1000;
        SHChangeNotifyPtr(SHCNE_ASSOCCHANGED, SHCNF_FLUSH, IntPtr.Zero, IntPtr.Zero);
        try
        {
            var tool = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "ie4uinit.exe");
            if (File.Exists(tool))
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(tool, "-show")
                    { UseShellExecute = false, CreateNoWindow = true })?.Dispose();
        }
        catch (Exception) { }
    }

    [DllImport("shell32.dll", EntryPoint = "SHChangeNotify")]
    static extern void SHChangeNotifyPtr(int wEventId, uint uFlags, IntPtr dwItem1, IntPtr dwItem2);

    const uint FCSM_ICONFILE = 0x00000010;
    const uint FCS_FORCEWRITE = 0x00000002;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct SHFOLDERCUSTOMSETTINGS
    {
        public uint dwSize;
        public uint dwMask;
        public IntPtr pvid;
        public string? pszWebViewTemplate;
        public uint cchWebViewTemplate;
        public string? pszWebViewTemplateVersion;
        public string? pszInfoTip;
        public uint cchInfoTip;
        public IntPtr pclsid;
        public uint dwFlags;
        public string? pszIconFile;
        public uint cchIconFile;
        public int iIconIndex;
        public string? pszLogo;
        public uint cchLogo;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    static extern int SHGetSetFolderCustomSettings(ref SHFOLDERCUSTOMSETTINGS pfcs, string pszPath, uint dwReadWrite);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    static extern void SHChangeNotify(int wEventId, uint uFlags, string? dwItem1, string? dwItem2);
}
