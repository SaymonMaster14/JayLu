using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace JayLu.Models;

/// <summary>
/// Um perfil: o runtime, a pasta do jogo e os ajustes de lançamento.
/// Gravado em <c>profiles\*.jaylu-profile</c> (JSON), ao lado do programa.
/// </summary>
public sealed class LaunchProfile
{
    public const string Extension = ".jaylu-profile";
    public const int CurrentVersion = 1;

    public int SchemaVersion { get; set; } = CurrentVersion;
    public string Name { get; set; } = "Novo perfil";
    public string Note { get; set; } = string.Empty;
    public DateTime UpdatedUtc { get; set; } = DateTime.UtcNow;

    /// <summary>Pasta do motor (com <c>bin\larp.exe</c>, <c>bin\jaylu.exe</c> ou <c>larp.exe</c> na raiz).</summary>
    public string RuntimeRoot { get; set; } = string.Empty;

    /// <summary>Pasta que contém <c>game_scarlett_master.exe</c>.</summary>
    public string GameDir { get; set; } = string.Empty;

    public ConsoleKind Console { get; set; } = ConsoleKind.SeriesS;
    public int StreamBudgetMb { get; set; } = 2500;
    public int CardBudgetMb { get; set; }

    public string Resolution { get; set; } = "1920x1080";
    public int FrameRate { get; set; } = 60;
    public DisplayMode DisplayMode { get; set; } = DisplayMode.Windowed;
    public int? RefreshHz { get; set; }

    public UpscalerKind Upscaler { get; set; } = UpscalerKind.Dlss;
    public UpscalerScale UpscalerScale { get; set; } = UpscalerScale.Performance;
    public int FrameGeneration { get; set; }
    public TextureDetail TextureDetail { get; set; } = TextureDetail.OneDown;

    public PromptStyle Prompts { get; set; } = PromptStyle.Auto;
    public string Controls { get; set; } = "auto";
    public bool Hdr { get; set; }
    public bool FrameGenUnlocker { get; set; }
    public bool RefuseHostDlls { get; set; }

    /// <summary>
    /// Qualidades do título (chaves da seção <c>[untested]</c>) trocadas da
    /// escolha do título. Vazio: o título decide.
    /// </summary>
    public Dictionary<string, string> Quality { get; set; } = new();

    public LaunchMode Mode { get; set; } = LaunchMode.Game;

    /// <summary>Pular a intro (até o menu).</summary>
    public bool SkipIntro { get; set; }

    /// <summary>Desligar o watchdog de 30 s do título: um stall longo não vira crash.</summary>
    public bool StopTitleWatchdog { get; set; }
    public ExtraWatches Extras { get; set; } = ExtraWatches.None;
    public bool WriteSettingsIni { get; set; } = true;
    public string ExtraArguments { get; set; } = string.Empty;

    /// <summary>
    /// Pasta efetiva onde estão o executável do motor (<c>jaylu.exe</c> ou <c>larp.exe</c>),
    /// <c>shader-replace\</c> e <c>D3D12\</c>. Aceita tanto o layout com subpasta <c>bin\</c>
    /// quanto uma pasta extraída direto com o executável na raiz (ou a própria pasta <c>bin\</c>).
    /// </summary>
    [JsonIgnore]
    public string BinPath
    {
        get
        {
            if (string.IsNullOrWhiteSpace(RuntimeRoot))
                return string.Empty;
            var bin = Path.Combine(RuntimeRoot, "bin");
            if (HasEngineExe(bin))
                return bin;
            if (HasEngineExe(RuntimeRoot))
                return RuntimeRoot;
            return bin;
        }
    }

    /// <summary>
    /// Raiz usada para <c>cache\</c> e <c>data\</c>. Se o usuário apontou direto
    /// para uma subpasta <c>bin\</c>, sobe um nível para não criar <c>bin\cache</c>.
    /// </summary>
    [JsonIgnore]
    public string StorageRoot
    {
        get
        {
            if (string.IsNullOrWhiteSpace(RuntimeRoot))
                return string.Empty;
            var trimmed = RuntimeRoot.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            if (Path.GetFileName(trimmed).Equals("bin", StringComparison.OrdinalIgnoreCase)
                && HasEngineExe(trimmed)
                && Path.GetDirectoryName(trimmed) is { Length: > 0 } parent)
                return parent;
            return RuntimeRoot;
        }
    }

    /// <summary>Executável do motor em <see cref="BinPath"/> (<c>jaylu.exe</c> ou <c>larp.exe</c>).</summary>
    [JsonIgnore]
    public string ExePath => ResolveEngineExe(BinPath) ?? Path.Combine(BinPath, "larp.exe");

    public static bool HasEngineExe(string dir) => ResolveEngineExe(dir) is not null;

    public static string? ResolveEngineExe(string dir)
    {
        if (string.IsNullOrWhiteSpace(dir)) return null;
        foreach (var name in new[] { "jaylu.exe", "larp.exe" })
        {
            var path = Path.Combine(dir, name);
            if (File.Exists(path)) return path;
        }
        return null;
    }

    [JsonIgnore]
    public string GameExePath => Path.Combine(GameDir, "game_scarlett_master.exe");

    [JsonIgnore]
    public string CachedConfig => Path.Combine(BinPath, "launcher.json");

    public LaunchProfile Clone(string name)
    {
        var copy = (LaunchProfile)MemberwiseClone();
        copy.Name = name;
        copy.UpdatedUtc = DateTime.UtcNow;
        // MemberwiseClone compartilharia o dicionário: editar a cópia mudaria
        // também o original.
        copy.Quality = new Dictionary<string, string>(Quality);
        return copy;
    }

    /// <summary>Os problemas que impedem um lançamento, em texto.</summary>
    public IReadOnlyList<string> Problems()
    {
        var list = new List<string>();
        if (string.IsNullOrWhiteSpace(RuntimeRoot))
            list.Add("Nenhuma pasta de runtime escolhida. Baixe e extraia o pacote ...-FULL.zip do larp e selecione a pasta extraída.");
        else if (!File.Exists(ExePath))
            list.Add($"Falta o executável do motor (larp.exe ou jaylu.exe) em {BinPath} (ou em {RuntimeRoot}). Baixe o ...-FULL.zip do larp (não o Source code nem o UPDATE.zip).");
        else
        {
            if (!Directory.Exists(Path.Combine(BinPath, "shader-replace")))
                list.Add($"Falta a pasta shader-replace em {BinPath}: baixe e extraia o pacote ...-FULL.zip completo do larp (não só o .exe ou UPDATE.zip).");
            if (!File.Exists(Path.Combine(BinPath, "D3D12", "D3D12Core.dll")))
                list.Add($"Falta D3D12\\D3D12Core.dll em {BinPath}: extraia o pacote ...-FULL.zip completo do larp e confira se o Windows Defender não bloqueou o arquivo.");
        }

        if (string.IsNullOrWhiteSpace(GameDir))
            list.Add("Nenhuma pasta do jogo escolhida.");
        else if (!File.Exists(GameExePath))
            list.Add($"Sem game_scarlett_master.exe em {GameDir}.");

        return list;
    }

    public bool IsRunnable => Problems().Count == 0;

    static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public string ToJson() => JsonSerializer.Serialize(this, Json);

    public static LaunchProfile? FromJson(string text)
    {
        try
        {
            var p = JsonSerializer.Deserialize<LaunchProfile>(text, Json);
            return p is { SchemaVersion: >= 1 and <= CurrentVersion } ? p : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Nome de arquivo seguro a partir do nome do perfil.</summary>
    public static string FileNameFor(string name)
    {
        var sb = new StringBuilder();
        foreach (var c in name.Trim())
            sb.Append(Path.GetInvalidFileNameChars().Contains(c) ? '_' : c);
        var stem = sb.ToString().Trim(' ', '.');
        return (stem.Length == 0 ? "perfil" : stem) + Extension;
    }
}
