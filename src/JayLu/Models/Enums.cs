namespace JayLu.Models;

/// <summary>O que o perfil manda o runtime fazer.</summary>
public enum ConsoleKind
{
    SeriesX,
    SeriesS,
}

public enum DisplayMode
{
    Windowed,
    Borderless,
    Fullscreen,
}

public enum UpscalerKind
{
    Off,
    Dlss,
    Fsr,
}

public enum UpscalerScale
{
    Native,
    UltraQuality,
    Quality,
    Balanced,
    Performance,
    UltraPerformance,
}

public enum PromptStyle
{
    Auto,
    Keys,
    Xbox,
    PlayStation,
}

public enum TextureDetail
{
    Full,
    OneDown,
    TwoDown,
}

public enum LaunchMode
{
    Game,
    PreloadOnly,
}

/// <summary>O que acompanha o jogo aberto.</summary>
public enum ExtraWatches
{
    /// <summary>Só o jogo, sem paineis.</summary>
    None,
    /// <summary>HUD de fps e memória da própria camada.</summary>
    Performance,
    /// <summary>Log da execução numa janela à parte.</summary>
    LogTail,
}
