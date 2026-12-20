using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Text.Json.Nodes;
using Microsoft.Win32;

namespace Aurora.Core;

/// <summary>
/// "Instalar com 1 clique": instala o Windhawk (pelo winget, o instalador oficial de programas do
/// Windows) e as duas extensões que o Aurora usa, baixadas do site oficial de extensões do Windhawk
/// (mods.windhawk.net). Faz o mesmo que o botão "Instalar" do próprio Windhawk: põe o arquivo
/// pronto da extensão na pasta dele e registra a extensão com as opções iniciais.
/// </summary>
public static class WindhawkInstaller
{
    const string ModsSite = "https://mods.windhawk.net/mods/";
    const string WindhawkKey = @"SOFTWARE\Windhawk";
    const string ModsKey = @"SOFTWARE\Windhawk\Engine\Mods\";

    /// <summary>Falta alguma coisa (o Windhawk ou uma das extensões)?</summary>
    public static bool Missing => !Windhawk.IsInstalled || Windhawk.Mods.Any(m => !Windhawk.ModInstalled(m)) || !SupportReady || !WindhawkServico.Rodando;

    /// <summary>Tudo instalado, só o Windhawk está desligado.</summary>
    public static bool SoDesligado => Windhawk.IsInstalled && Windhawk.Mods.All(Windhawk.ModInstalled) && SupportReady && !WindhawkServico.Rodando;

    // As extensões precisam destes arquivos de apoio ao lado delas. O próprio Windhawk os copia da pasta
    // dele quando instala uma extensão pela primeira vez; sem eles a extensão não carrega e nada muda.
    static readonly (string From, string To)[] Support =
        [("libc++.dll", "libc++.whl"), ("libunwind.dll", "libunwind.whl"), ("windhawk-mod-shim.dll", "windhawk-mod-shim.dll")];
    static readonly (string Compiler, string Folder)[] SupportArch = [("x86_64-w64-mingw32", "64"), ("i686-w64-mingw32", "32")];

    internal static bool SupportReady
    {
        get
        {
            if (!Windhawk.IsInstalled) return false;
            try { return Support.All(s => File.Exists(Path.Combine(AppDataPath(), "Engine", "Mods", "64", s.To))); }
            catch (Exception) { return true; } // sem como conferir: não insiste
        }
    }

    static void CopySupport()
    {
        var compiler = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Windhawk", "Compiler");
        foreach (var (arch, folder) in SupportArch)
        {
            var dest = Path.Combine(AppDataPath(), "Engine", "Mods", folder);
            Directory.CreateDirectory(dest);
            foreach (var (from, to) in Support)
            {
                var src = Path.Combine(compiler, arch, "bin", from);
                var dst = Path.Combine(dest, to);
                if (File.Exists(src) && (!File.Exists(dst) || new FileInfo(dst).Length != new FileInfo(src).Length))
                    File.Copy(src, dst, true);
            }
        }
    }

    /// <summary>Respostas do modo com permissão (código de saída do processo).</summary>
    public static string Message(int code) => code switch
    {
        0 => "",
        10 => "O winget (instalador de programas do Windows) não foi encontrado. Instale o Windhawk pelo site windhawk.net e clique de novo.",
        11 => "A instalação do Windhawk não terminou. Tente de novo ou instale pelo site windhawk.net.",
        12 => "Este Windhawk está no modo portátil; instale as extensões pelo próprio Windhawk.",
        13 => "Este computador não é de 64 bits comum (x64); instale as extensões pelo próprio Windhawk.",
        14 => "O Windhawk está instalado, mas não quis ligar. Reinicie o PC e tente de novo.",
        20 => "Não deu para baixar as extensões. Confira a internet e tente de novo.",
        _ => "Algo deu errado na instalação (código " + code + ").",
    };

    /// <summary>Pede a permissão do Windows e instala o que falta. Devolve o código (0 = deu certo, -1 = disse "Não").</summary>
    public static Task<int> RequestAsync() => Task.Run(() =>
    {
        var psi = new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = true, Verb = "runas" };
        psi.ArgumentList.Add("--windhawk-instalar");
        try
        {
            using var p = Process.Start(psi)!;
            if (!p.WaitForExit(TimeSpan.FromMinutes(10))) return 99;
            return p.ExitCode;
        }
        catch (Win32Exception) { return -1; }
    });

    /// <summary>Roda só no modo com permissão de administrador.</summary>
    public static int RunElevated()
    {
        try
        {
            if (!Windhawk.IsInstalled)
            {
                var code = InstallWindhawk();
                if (code != 0) return code;
            }
            if (ReadIni("Portable") == "1") return 12;
            if (RuntimeInformation.OSArchitecture != Architecture.X64) return 13;
            if (!SupportReady)
            {
                CopySupport();
                // Extensões já registradas que não carregaram por falta dos arquivos: desliga e liga de novo,
                // como no botão do próprio Windhawk, para ele tentar carregar outra vez.
                foreach (var mod in Windhawk.Mods.Where(Windhawk.ModEnabled))
                    using (var key = Registry.LocalMachine.OpenSubKey(ModsKey + mod, true))
                    {
                        key?.SetValue("Disabled", 1, RegistryValueKind.DWord);
                        Thread.Sleep(1500);
                        key?.SetValue("Disabled", 0, RegistryValueKind.DWord);
                    }
            }

            using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(3) };
            http.DefaultRequestHeaders.UserAgent.ParseAdd("Aurora/0.5 (+https://github.com/RianAlvesTi/aurora)");
            foreach (var mod in Windhawk.Mods)
                // Task.Run: sem isso o download espera pela tela do próprio Aurora, que está parada esperando ele (travava).
                if (!Windhawk.ModInstalled(mod)) Task.Run(() => InstallMod(http, mod)).GetAwaiter().GetResult();

            if (!WindhawkServico.LigarElevado()) return 14;
            StartTray();
            return 0;
        }
        catch (HttpRequestException) { return 20; }
        catch (TaskCanceledException) { return 20; }
        catch (Exception) { return 1; }
    }

    static int InstallWindhawk()
    {
        var psi = new ProcessStartInfo("winget")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        foreach (var a in new[] { "install", "--id", "RamenSoftware.Windhawk", "--exact", "--source", "winget", "--silent",
                     "--accept-package-agreements", "--accept-source-agreements", "--disable-interactivity" })
            psi.ArgumentList.Add(a);
        try
        {
            using var p = Process.Start(psi)!;
            p.WaitForExit(TimeSpan.FromMinutes(8));
        }
        catch (Win32Exception) { return 10; }

        // O Windhawk cria a parte dele no registro quando abre pela primeira vez.
        for (int i = 0; i < 40 && !Windhawk.IsInstalled; i++) Thread.Sleep(500);
        if (!Windhawk.IsInstalled) return 11;
        StartTray();
        for (int i = 0; i < 20 && Registry.LocalMachine.OpenSubKey(WindhawkKey) == null; i++) Thread.Sleep(500);
        return 0;
    }

    static void StartTray()
    {
        if (Process.GetProcessesByName("windhawk").Length > 0) return;
        var exe = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Windhawk", "windhawk.exe");
        try { Process.Start(new ProcessStartInfo(exe, "-tray-only") { UseShellExecute = false })?.Dispose(); }
        catch (Win32Exception) { }
    }

    static async Task InstallMod(HttpClient http, string mod)
    {
        // Última versão publicada.
        var versions = JsonNode.Parse(await http.GetStringAsync($"{ModsSite}{mod}/versions.json"))!.AsArray();
        var version = versions
            .Select(v => v?["version"]?.GetValue<string>())
            .OfType<string>()
            .Where(v => Version.TryParse(v, out _))
            .MaxBy(v => Version.Parse(v)) ?? throw new HttpRequestException("sem versão");
        if (!version.All(c => char.IsAsciiDigit(c) || c == '.')) throw new HttpRequestException("versão estranha");

        var source = await http.GetStringAsync($"{ModsSite}{mod}/{version}.wh.cpp");
        var meta = Metadata(source);
        if (meta.GetValueOrDefault("id") is not [var id] || id != mod) throw new HttpRequestException("extensão errada");
        var dll = await http.GetByteArrayAsync($"{ModsSite}{mod}/{version}_64.dll");
        if (dll.Length < 1024 || dll[0] != 'M' || dll[1] != 'Z') throw new HttpRequestException("arquivo estranho");

        var appData = AppDataPath();
        var fileName = $"{mod}_{version}_{Random.Shared.Next(100000, 1000000)}.dll";
        var dllFolder = Path.Combine(appData, "Engine", "Mods", "64");
        Directory.CreateDirectory(dllFolder);
        File.WriteAllBytes(Path.Combine(dllFolder, fileName), dll);
        var srcFolder = Path.Combine(appData, "ModsSource");
        Directory.CreateDirectory(srcFolder);
        File.WriteAllText(Path.Combine(srcFolder, mod + ".wh.cpp"), source);

        using (var key = Registry.LocalMachine.CreateSubKey(ModsKey + mod))
        {
            key.SetValue("LibraryFileName", fileName, RegistryValueKind.String);
            key.SetValue("Disabled", 0, RegistryValueKind.DWord);
            key.SetValue("Include", string.Join("|", meta.GetValueOrDefault("include") ?? []), RegistryValueKind.String);
            key.SetValue("Exclude", string.Join("|", meta.GetValueOrDefault("exclude") ?? []), RegistryValueKind.String);
            key.SetValue("Architecture", string.Join("|", meta.GetValueOrDefault("architecture") ?? []), RegistryValueKind.String);
            key.SetValue("Version", version, RegistryValueKind.String);
            using (var settings = key.CreateSubKey("Settings"))
                foreach (var (name, value) in InitialSettings(source))
                    settings.SetValue(name, value, value is int ? RegistryValueKind.DWord : RegistryValueKind.String);
            // Por último: o Windhawk vê o horário mudar e carrega a extensão.
            key.SetValue("SettingsChangeTime", (int)(DateTimeOffset.UtcNow.ToUnixTimeSeconds() & 0x7FFFFFFF), RegistryValueKind.DWord);
        }

        // Para o Windhawk mostrar a versão certa e avisar de atualizações.
        var profile = Path.Combine(appData, "userprofile.json");
        try
        {
            var root = File.Exists(profile) ? JsonNode.Parse(File.ReadAllText(profile))!.AsObject() : new JsonObject();
            if (root["mods"] is not JsonObject mods) root["mods"] = mods = new JsonObject();
            mods[mod] = new JsonObject { ["latestVersion"] = version, ["version"] = version };
            File.WriteAllText(profile, root.ToJsonString(new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception) { } // só informativo
    }

    internal static string AppDataPath()
    {
        var p = ReadIni("AppDataPath");
        return string.IsNullOrEmpty(p)
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Windhawk")
            : Environment.ExpandEnvironmentVariables(p);
    }

    static string? ReadIni(string name)
    {
        var ini = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Windhawk", "windhawk.ini");
        if (!File.Exists(ini)) return null;
        foreach (var line in File.ReadLines(ini))
            if (line.StartsWith(name + "=")) return line[(name.Length + 1)..].Trim();
        return null;
    }

    /// <summary>Lê o cabeçalho "// @id ...", "// @include ..." etc. do código da extensão.</summary>
    internal static Dictionary<string, List<string>> Metadata(string source)
    {
        var result = new Dictionary<string, List<string>>();
        bool on = false;
        foreach (var raw in source.AsSpan().EnumerateLines())
        {
            var line = raw.Trim().ToString();
            if (line == "// ==WindhawkMod==") { on = true; continue; }
            if (line == "// ==/WindhawkMod==") break;
            if (!on || !line.StartsWith("// @")) continue;
            var body = line[4..];
            var sp = body.IndexOfAny([' ', '\t']);
            if (sp < 0) continue;
            var name = body[..sp];
            if (name.Contains(':')) continue; // textos traduzidos, como @name:pt-BR
            (result.TryGetValue(name, out var list) ? list : result[name] = []).Add(body[(sp + 1)..].Trim());
        }
        return result;
    }

    /// <summary>
    /// Opções iniciais da extensão, lidas da parte "WindhawkModSettings" do código, no mesmo formato
    /// que o Windhawk grava (ex.: controlStyles[0].styles[0]). Verdadeiro/falso viram 1/0.
    /// </summary>
    internal static Dictionary<string, object> InitialSettings(string source)
    {
        var result = new Dictionary<string, object>();
        bool on = false;
        string? nested = null;
        int index = -1;
        foreach (var raw in source.AsSpan().EnumerateLines())
        {
            var line = raw.ToString().TrimEnd();
            if (line.Trim() == "// ==WindhawkModSettings==") { on = true; continue; }
            if (line.Trim() == "// ==/WindhawkModSettings==") break;
            if (!on) continue;

            if (line.StartsWith("- "))
            {
                nested = null;
                if (Split(line[2..]) is not { } top || top.Key.StartsWith('$')) continue;
                if (top.Value == "") { nested = top.Key; index = -1; }
                else Add(result, top.Key, top.Value);
                continue;
            }
            if (nested == null) continue;
            var t = line.TrimStart();
            int indent = line.Length - t.Length;
            if (indent == 2 && t.StartsWith("- - ") && Split(t[4..]) is { } first)
            {
                index++;
                if (!first.Key.StartsWith('$')) Add(result, $"{nested}[{index}].{first.Key}", first.Value);
            }
            else if (indent == 4 && t.StartsWith("- ") && index >= 0 && Split(t[2..]) is { } more && !more.Key.StartsWith('$'))
                Add(result, $"{nested}[{index}].{more.Key}", more.Value);
        }
        return result;
    }

    static (string Key, string Value)? Split(string s)
    {
        int colon = s.StartsWith('"') ? s.IndexOf(':', Math.Max(1, s.IndexOf('"', 1))) : s.IndexOf(':');
        if (colon < 0) return null;
        return (s[..colon].Trim().Trim('"'), s[(colon + 1)..].Trim());
    }

    static void Add(Dictionary<string, object> result, string name, string value)
    {
        if (value.StartsWith('[') && value.EndsWith(']'))
        {
            var items = value[1..^1].Split(',', StringSplitOptions.TrimEntries);
            for (int i = 0; i < items.Length; i++) result[$"{name}[{i}]"] = Scalar(items[i]);
            return;
        }
        if (value is ">-" or "|") return; // texto longo em várias linhas: não acontece nas duas extensões
        result[name] = Scalar(value);
    }

    static object Scalar(string v) => v switch
    {
        "true" => 1,
        "false" => 0,
        _ when v.Length >= 2 && (v[0] == '"' || v[0] == '\'') && v[^1] == v[0] => v[1..^1],
        _ when int.TryParse(v, out var n) => n,
        _ => v,
    };
}
