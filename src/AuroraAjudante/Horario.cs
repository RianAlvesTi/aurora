using Microsoft.Win32;
using static AuroraAjudante.Win;

namespace AuroraAjudante;

/// <summary>
/// "Claro de dia, escuro de noite": troca o tema do Windows (e, se a pessoa escolheu, a imagem de fundo)
/// nos horários marcados no painel. Só age quando o período muda: se a pessoa trocar o tema na mão no meio
/// do dia, o ajudante respeita até o próximo horário.
/// </summary>
sealed unsafe class Horario
{
    const string Chave = @"HKEY_CURRENT_USER\Software\Aurora";
    const string Personalize = @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";

    bool? _ultimoDia;   // período que o ajudante já aplicou (null = ainda nenhum)

    public static bool Ligado => Registry.GetValue(Chave, "TemaAuto", null) is int v && v != 0;

    static TimeSpan Ler(string nome, TimeSpan padrao) =>
        Registry.GetValue(Chave, nome, null) is string s && TimeSpan.TryParse(s, out var t) && t >= TimeSpan.Zero && t < TimeSpan.FromDays(1)
            ? t : padrao;

    /// <summary>É dia agora? (entre o horário do claro e o do escuro; funciona mesmo se o escuro vier antes.)</summary>
    public static bool EhDia(DateTime agora, TimeSpan claro, TimeSpan escuro)
    {
        var t = agora.TimeOfDay;
        return claro <= escuro ? t >= claro && t < escuro : t >= claro || t < escuro;
    }

    /// <summary>As escolhas mudaram no painel: aplica o período de agora na hora.</summary>
    public void Recarregar() { _ultimoDia = null; Conferir(); }

    /// <summary>Chamado a cada minuto.</summary>
    public void Conferir()
    {
        if (!Ligado) { _ultimoDia = null; return; }
        bool dia = EhDia(DateTime.Now, Ler("TemaClaroAs", new(7, 0, 0)), Ler("TemaEscuroAs", new(18, 30, 0)));
        if (dia == _ultimoDia) return;
        _ultimoDia = dia;

        uint claro = dia ? 1u : 0u;
        bool mudou = Registry.GetValue(Personalize, "SystemUsesLightTheme", null) is not int atual || (uint)atual != claro
                     || Registry.GetValue(Personalize, "AppsUseLightTheme", null) is not int apps || (uint)apps != claro;
        if (mudou)
        {
            Registry.SetValue(Personalize, "AppsUseLightTheme", (int)claro, RegistryValueKind.DWord);
            Registry.SetValue(Personalize, "SystemUsesLightTheme", (int)claro, RegistryValueKind.DWord);
            // No tema claro o Windows não deixa a cor de destaque na barra.
            if (dia) Registry.SetValue(Personalize, "ColorPrevalence", 0, RegistryValueKind.DWord);
            Avisar("ImmersiveColorSet");
            Avisar("WindowsThemeElement");
        }

        if (Registry.GetValue(Chave, dia ? "PapelDia" : "PapelNoite", null) is string img && img != "" && File.Exists(img))
            fixed (char* p = img)
                SystemParametersInfoW(0x0014 /*SPI_SETDESKWALLPAPER*/, 0, p, 0x01 | 0x02);
    }

    static void Avisar(string area)
    {
        fixed (char* s = area)
            SendMessageTimeoutW(0xFFFF, 0x001A /*WM_SETTINGCHANGE*/, 0, (nint)s, 0x0002 /*SMTO_ABORTIFHUNG*/, 1000, out _);
    }
}
