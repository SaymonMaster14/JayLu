using System.IO;
using System.Text;
using JayLu.Models;

namespace JayLu.Services;

/// <summary>
/// Monta o ambiente e o arquivo de ajustes a partir de um perfil, e inicia o
/// processo do jogo.
///
/// O arquivo de ajustes fica na pasta de dados do runtime e o próprio jogo
/// escreve nele; por isso as opções do perfil são gravadas antes de cada
/// abertura, e as linhas que o perfil não cita ficam como estão.
/// </summary>
public sealed class LaunchBuilder
{
    /// <summary>Nome do executável do jogo dentro da pasta dele.</summary>
    public const string GameExeName = "game_scarlett_master.exe";

    /// <summary>Id da pasta de dados do jogo (a mesma que o título usa).</summary>
    public const string TitleId = "7952987A";

    /// <summary>Chaves de qualidade oferecidas na aba Avançado (valores exatos de settings.rs).</summary>
    public static readonly (string Key, string Label, string[] Values)[] QualityKeys =
    {
        ("graphics_quality_preset", "Predefinição geral", new[] { "0", "1", "2", "3" }),
        ("lighting_quality", "Iluminação", new[] { "low", "medium", "high", "ultra" }),
        ("reflection_quality", "Reflexos", new[] { "low", "medium", "high", "ultra" }),
        ("shadow_soft_shadows", "Sombras suaves", new[] { "low", "medium", "high", "ultra" }),
        ("rt_directional_shadows", "Sombras de sol por ray tracing", new[] { "low", "medium", "high", "ultra" }),
        ("rt_local_shadows", "Sombras locais por ray tracing", new[] { "low", "medium", "high", "ultra" }),
        ("water_quality", "Água", new[] { "low", "medium", "high", "ultra" }),
        ("volumetrics_quality", "Volumetria", new[] { "low", "medium", "high", "ultra" }),
        ("grass_lod", "Distância da vegetação", new[] { "0.25", "0.5", "0.75", "1", "1.5", "2", "4" }),
        ("lod_scale", "Distância dos objetos", new[] { "0.25", "0.5", "0.75", "1", "1.5", "2", "4" }),
        ("texture_quality", "Qualidade das texturas", new[] { "low", "medium", "high", "ultra" }),
        ("particle_quality", "Partículas", new[] { "low", "medium", "high", "ultra" }),
        ("vrs_enabled", "Sombreamento de taxa variável", new[] { "off", "on" }),
    };

    public sealed record Built(
        string Exe,
        string Arguments,
        string WorkingDirectory,
        string DataDir,
        IReadOnlyDictionary<string, string> Environment,
        IReadOnlyList<string> Notes);

    public Built Build(LaunchProfile p)
    {
        var problems = p.Problems();
        if (problems.Count > 0)
            throw new InvalidOperationException(problems[0]);

        var notes = new List<string>();
        var env = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            // Nome da camada no ambiente (o binário se chama jaylu.exe; as
            // variáveis mantêm o prefixo do projeto de origem).
            ["LARP_GAME_DIR"] = p.GameDir,
            ["LARP_CACHE_DIR"] = Path.Combine(p.StorageRoot, "cache"),
            ["LARP_DATA_DIR"] = Path.Combine(p.StorageRoot, "data"),
            ["LARP_SHADER_REPLACE"] = Path.Combine(p.BinPath, "shader-replace"),
            ["LARP_SDL_PATH"] = p.BinPath,
            ["LARP_DISPLAY_MODE"] = p.DisplayMode.ToString().ToLowerInvariant(),
            ["LARP_CONTROLS"] = p.Controls,
            ["LARP_PROMPTS"] = p.Prompts switch
            {
                PromptStyle.Keys => "keys",
                PromptStyle.Xbox => "xbox",
                PromptStyle.PlayStation => "playstation",
                _ => "auto",
            },
            ["LARP_CVV"] = p.RefuseHostDlls ? "1" : "0",
        };

        var hasDlss = Directory.Exists(Path.Combine(p.BinPath, "dlss"));
        var hasFsr = Directory.Exists(Path.Combine(p.BinPath, "fsr"));
        if (hasDlss)
            env["LARP_DLSS_PATH"] = Path.Combine(p.BinPath, "dlss");
        if (hasFsr)
            env["LARP_FSR_PATH"] = Path.Combine(p.BinPath, "fsr");
        if (!hasDlss && !hasFsr)
            notes.Add("Sem as pastas dlss/fsr do pacote FULL.zip do larp: o perfil cai no upscaler do próprio jogo.");

        if (p.RefreshHz is { } hz && p.DisplayMode == DisplayMode.Fullscreen)
            env["LARP_DISPLAY_REFRESH"] = hz.ToString();

        if (p.Hdr)
            env["LARP_HDR"] = "1";

        if (p.FrameGenUnlocker)
        {
            if (Directory.Exists(Path.Combine(p.StorageRoot, "mfg"))
                || Directory.Exists(Path.Combine(p.BinPath, "mfg")))
                env["LARP_MFG_UNLOCKER"] = "1";
            else
                notes.Add("Sem a pasta mfg: o desbloqueio de geração de quadros fica de fora.");
        }

        if (p.Extras == ExtraWatches.LogTail)
            env["LARP_LOG"] = "info,larp=debug";

        if (p.SkipIntro)
            env["LARP_SKIP_INTRO"] = "1";

        // Um travamento longo não termina com o vigia do jogo como se fosse
        // queda. Contra: uma trava de verdade continua trava.
        if (p.StopTitleWatchdog)
            env["LARP_TITLE_WATCHDOG"] = "0";

        if (p.WriteSettingsIni)
            WriteSettings(Path.Combine(env["LARP_DATA_DIR"], TitleId, "settings.ini"), p, notes);
        else
            notes.Add("O arquivo de ajustes não foi regravado: valem os ajustes que já estão nele.");

        var args = new StringBuilder();
        args.Append("run \"").Append(p.GameExePath).Append('"');
        if (p.Mode == LaunchMode.Game)
            args.Append(" --execute");
        args.Append(" --console ").Append(p.Console == ConsoleKind.SeriesS ? "series-s" : "series-x");
        if (p.StreamBudgetMb > 0)
            args.Append(" --stream-budget ").Append(p.StreamBudgetMb);
        if (p.CardBudgetMb > 0)
            args.Append(" --card-budget ").Append(p.CardBudgetMb);
        if (!string.IsNullOrWhiteSpace(p.ExtraArguments))
            args.Append(' ').Append(p.ExtraArguments.Trim());

        return new Built(p.ExePath, args.ToString(), p.BinPath, env["LARP_DATA_DIR"], env, notes);
    }

    static void WriteSettings(string path, LaunchProfile p, List<string> notes)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);

        var lines = File.Exists(path)
            ? new List<string>(File.ReadAllLines(path))
            : new List<string>();

        void Put(string key, string value, string targetSection)
        {
            var line = $"{key} = {value}";
            var at = FindKey(lines, key, targetSection);
            if (at >= 0)
            {
                lines[at] = line;
                return;
            }

            var sectionAt = EnsureSection(lines, targetSection);
            lines.Insert(SectionEnd(lines, sectionAt), line);
        }

        if (!File.Exists(path))
        {
            lines.Clear();
            lines.Add("; Ajustes do programa para este jogo.");
            lines.Add("[picture]");
            lines.Add("resolution = 1280x720");
            lines.Add("upscaler = off");
            lines.Add(string.Empty);
            lines.Add("[untested]");
            lines.Add("water_quality = default");
            lines.Add(string.Empty);
        }

        Put("resolution", p.Resolution, "picture");
        Put("frame_rate", p.FrameRate.ToString(), "picture");
        Put("upscaler", p.Upscaler switch { UpscalerKind.Dlss => "dlss", UpscalerKind.Fsr => "fsr", _ => "off" }, "picture");
        Put("upscaler_mode", p.UpscalerScale switch
        {
            UpscalerScale.Native => "native",
            UpscalerScale.UltraQuality => "ultra quality",
            UpscalerScale.Quality => "quality",
            UpscalerScale.Balanced => "balanced",
            UpscalerScale.Performance => "performance",
            _ => "ultra performance",
        }, "picture");
        Put("texture_detail", p.TextureDetail switch
        {
            TextureDetail.OneDown => "1 level down",
            TextureDetail.TwoDown => "2 levels down",
            _ => "full",
        }, "picture");
        Put("frame_generation", p.FrameGeneration switch { 1 => "2x", 2 => "3x", 3 => "4x", _ => "off" }, "picture");

        foreach (var (key, value) in p.Quality)
            Put(key, value, "untested");

        try
        {
            File.WriteAllLines(path, lines);
        }
        catch (IOException e)
        {
            notes.Add($"O arquivo de ajustes não pôde ser gravado ({e.GetType().Name}); o jogo usa o que já estava.");
        }
    }

    static int FindKey(List<string> lines, string key, string section)
    {
        var inSection = false;
        for (int i = 0; i < lines.Count; i++)
        {
            var t = lines[i].Trim();
            if (t.StartsWith('['))
            {
                inSection = t.Equals($"[{section}]", StringComparison.OrdinalIgnoreCase);
                continue;
            }
            if (!inSection) continue;
            var eq = t.IndexOf('=');
            if (eq > 0 && t[..eq].Trim().Equals(key, StringComparison.OrdinalIgnoreCase))
                return i;
        }
        return -1;
    }

    static int EnsureSection(List<string> lines, string section)
    {
        for (int i = 0; i < lines.Count; i++)
            if (lines[i].Trim().Equals($"[{section}]", StringComparison.OrdinalIgnoreCase))
                return i;
        lines.Add($"[{section}]");
        return lines.Count - 1;
    }

    static int SectionEnd(List<string> lines, int sectionAt)
    {
        var end = sectionAt + 1;
        while (end < lines.Count && !lines[end].Trim().StartsWith('['))
            end++;
        while (end > sectionAt + 1 && lines[end - 1].Trim().Length == 0)
            end--;
        return end;
    }
}
