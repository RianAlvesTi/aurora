using System.Windows.Media;

namespace Aurora.Core;

/// <summary>Tudo o que o painel deixa escolher (parte oficial do Windows).</summary>
public sealed class VisualSettings
{
    public bool Dark { get; set; }
    public Color Accent { get; set; }
    public bool AccentOnTaskbar { get; set; }
    public bool Transparency { get; set; }
    public bool Shadows { get; set; }
    public bool IconsLeft { get; set; }
    public bool ShowSearch { get; set; }
    public bool ShowTaskView { get; set; }
    public bool ShowWidgets { get; set; }
    /// <summary>Menu Iniciar: 0 = padrão, 1 = mais fixados, 2 = mais recomendações.</summary>
    public int StartLayout { get; set; }
    public bool StartRecentApps { get; set; }
    public bool StartRecentFiles { get; set; }
    public bool StartTips { get; set; }
    /// <summary>Imagem nova para o papel de parede; null = manter o atual.</summary>
    public string? WallpaperPath { get; set; }
}

public static class SystemSettings
{
    public static VisualSettings Read()
    {
        uint Dw(string p, string n, uint def) => Reg.GetDword(p, n) ?? def;
        var abgr = Reg.GetDword(Reg.Accent, "AccentColorMenu") ?? 0xFFD77800;
        return new VisualSettings
        {
            Dark = Dw(Reg.Personalize, "SystemUsesLightTheme", 0) == 0,
            Accent = FromAbgr(abgr),
            AccentOnTaskbar = Dw(Reg.Personalize, "ColorPrevalence", 0) == 1,
            Transparency = Dw(Reg.Personalize, "EnableTransparency", 1) == 1,
            Shadows = Native.GetDropShadow(),
            IconsLeft = Dw(Reg.Advanced, "TaskbarAl", 1) == 0,
            ShowSearch = Dw(Reg.Search, "SearchboxTaskbarMode", 1) != 0,
            ShowTaskView = Dw(Reg.Advanced, "ShowTaskViewButton", 1) == 1,
            ShowWidgets = Dw(Reg.Advanced, "TaskbarDa", 1) == 1,
            StartLayout = (int)Dw(Reg.Advanced, "Start_Layout", 0),
            StartRecentApps = Dw(Reg.Advanced, "Start_TrackProgs", 1) == 1,
            StartRecentFiles = Dw(Reg.Advanced, "Start_TrackDocs", 1) == 1,
            StartTips = Dw(Reg.Advanced, "Start_IrisRecommendations", 1) == 1,
        };
    }

    /// <summary>Aplica as escolhas. Devolve a lista do que o Windows não deixou mudar.</summary>
    public static List<string> Apply(VisualSettings s)
    {
        var problems = new List<string>();
        void Try(string label, Action a)
        {
            try { a(); }
            catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException)
            { problems.Add($"{label} (o Windows bloqueia essa mudança)"); }
        }

        var before = Read();

        // Tema e cores
        Try("tema", () =>
        {
            Reg.SetDword(Reg.Personalize, "AppsUseLightTheme", s.Dark ? 0u : 1u);
            Reg.SetDword(Reg.Personalize, "SystemUsesLightTheme", s.Dark ? 0u : 1u);
        });
        Try("transparência", () => Reg.SetDword(Reg.Personalize, "EnableTransparency", s.Transparency ? 1u : 0u));
        // No tema claro o Windows não deixa a barra colorida, então só liga no escuro.
        Try("cor na barra", () => Reg.SetDword(Reg.Personalize, "ColorPrevalence", s.AccentOnTaskbar && s.Dark ? 1u : 0u));
        Try("cor de destaque", () => ApplyAccent(s.Accent));

        // Sombras nas janelas (parte do "equilíbrio": só o que faz diferença no visual)
        if (s.Shadows != before.Shadows)
        {
            Native.SetDropShadow(s.Shadows);
            Try("efeitos visuais", () => Reg.SetDword(Reg.VisualEffects, "VisualFXSetting", 3)); // 3 = personalizado
        }

        // Barra de tarefas
        Try("posição dos ícones", () => Reg.SetDword(Reg.Advanced, "TaskbarAl", s.IconsLeft ? 0u : 1u));
        Try("botão Visão de tarefas", () => Reg.SetDword(Reg.Advanced, "ShowTaskViewButton", s.ShowTaskView ? 1u : 0u));
        if (s.ShowWidgets != before.ShowWidgets)
        {
            try { Reg.SetDword(Reg.Advanced, "TaskbarDa", s.ShowWidgets ? 1u : 0u); }
            catch (UnauthorizedAccessException)
            {
                // O Windows protege essa opção: só a tela de Configurações pode mudar.
                problems.Add("botão Widgets (abri as Configurações: ligue ou desligue \"Widgets\" lá)");
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("ms-settings:taskbar") { UseShellExecute = true });
            }
        }
        if (s.ShowSearch != before.ShowSearch)
            Try("botão Pesquisa", () => Reg.SetDword(Reg.Search, "SearchboxTaskbarMode", s.ShowSearch ? 1u : 0u)); // 1 = só o ícone

        // Menu Iniciar (vale na próxima vez que o menu abrir)
        Try("Menu Iniciar", () =>
        {
            Reg.SetDword(Reg.Advanced, "Start_Layout", (uint)Math.Clamp(s.StartLayout, 0, 2));
            Reg.SetDword(Reg.Advanced, "Start_TrackProgs", s.StartRecentApps ? 1u : 0u);
            Reg.SetDword(Reg.Advanced, "Start_TrackDocs", s.StartRecentFiles ? 1u : 0u);
            Reg.SetDword(Reg.Advanced, "Start_IrisRecommendations", s.StartTips ? 1u : 0u);
        });

        // Papel de parede (estilo "preencher a tela")
        if (s.WallpaperPath != null)
        {
            Try("papel de parede", () =>
            {
                Reg.Set(Reg.Desktop, "WallpaperStyle", "10", Microsoft.Win32.RegistryValueKind.String);
                Reg.Set(Reg.Desktop, "TileWallpaper", "0", Microsoft.Win32.RegistryValueKind.String);
                if (!Native.SetWallpaper(s.WallpaperPath)) problems.Add("papel de parede (não consegui trocar)");
            });
        }

        BroadcastAll();
        return problems;
    }

    static void ApplyAccent(Color c)
    {
        // Paleta de 8 tons que o Windows usa: 3 mais claros, a cor, 3 mais escuros e um último fixo.
        var palette = new byte[32];
        var old = Reg.Get(Reg.Accent, "AccentPalette") as byte[];
        double[] mix = [0.6, 0.4, 0.2, 0, -0.2, -0.4, -0.6];
        for (int i = 0; i < 7; i++)
        {
            var t = Shade(c, mix[i]);
            palette[i * 4] = t.R; palette[i * 4 + 1] = t.G; palette[i * 4 + 2] = t.B; palette[i * 4 + 3] = 0;
        }
        if (old is { Length: 32 }) Array.Copy(old, 28, palette, 28, 4);
        else { palette[28] = 0xD1; palette[29] = 0x34; palette[30] = 0x38; }

        Reg.Set(Reg.Accent, "AccentPalette", palette, Microsoft.Win32.RegistryValueKind.Binary);
        Reg.SetDword(Reg.Accent, "AccentColorMenu", ToAbgr(c));
        Reg.SetDword(Reg.Accent, "StartColorMenu", ToAbgr(Shade(c, -0.2)));
        Reg.SetDword(Reg.Dwm, "AccentColor", ToAbgr(c));
        uint argb = 0xC4000000u | ((uint)c.R << 16) | ((uint)c.G << 8) | c.B;
        Reg.SetDword(Reg.Dwm, "ColorizationColor", argb);
        Reg.SetDword(Reg.Dwm, "ColorizationAfterglow", argb);
        Reg.Set(Reg.Desktop, "AutoColorization", 0, Microsoft.Win32.RegistryValueKind.DWord); // não pegar cor do papel de parede
    }

    public static void BroadcastAll()
    {
        Native.Broadcast("ImmersiveColorSet");
        Native.Broadcast("WindowsThemeElement");
        Native.Broadcast("TraySettings");
    }

    /// <summary>Mistura com branco (positivo) ou preto (negativo).</summary>
    public static Color Shade(Color c, double amount)
    {
        byte M(byte v) => amount >= 0
            ? (byte)Math.Round(v + (255 - v) * amount)
            : (byte)Math.Round(v * (1 + amount));
        return Color.FromRgb(M(c.R), M(c.G), M(c.B));
    }

    static uint ToAbgr(Color c) => 0xFF000000u | ((uint)c.B << 16) | ((uint)c.G << 8) | c.R;
    static Color FromAbgr(uint v) => Color.FromRgb((byte)(v & 0xFF), (byte)((v >> 8) & 0xFF), (byte)((v >> 16) & 0xFF));
}
