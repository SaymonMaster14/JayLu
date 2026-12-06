using JayLu.Models;

namespace JayLu.Services;

public sealed record Pick<T>(T Value, string Label);

/// <summary>As listas de escolha, uma por ajuste.</summary>
public static class Options
{
    public static readonly Pick<ConsoleKind>[] Consoles =
    {
        new(ConsoleKind.SeriesX, "Série X"),
        new(ConsoleKind.SeriesS, "Série S"),
    };

    public static readonly Pick<DisplayMode>[] Displays =
    {
        new(DisplayMode.Windowed, "Janela"),
        new(DisplayMode.Borderless, "Sem borda"),
        new(DisplayMode.Fullscreen, "Tela cheia"),
    };

    /// <summary>Resoluções que o título aceita sem tropeçar no próprio layout.</summary>
    public static readonly Pick<string>[] Resolutions =
    {
        new("3840x2160", "3840 × 2160 (4K)"),
        new("2560x1440", "2560 × 1440"),
        new("1920x1080", "1920 × 1080"),
        new("1664x936", "1664 × 936"),
        new("1280x720", "1280 × 720"),
    };

    public static readonly Pick<int>[] FrameRates =
    {
        new(30, "30"),
        new(40, "40"),
        new(60, "60"),
    };

    public static readonly Pick<UpscalerKind>[] Upscalers =
    {
        new(UpscalerKind.Dlss, "DLSS (NVIDIA)"),
        new(UpscalerKind.Fsr, "FSR (AMD)"),
        new(UpscalerKind.Off, "Do título"),
    };

    public static readonly Pick<UpscalerScale>[] Scales =
    {
        new(UpscalerScale.Performance, "Desempenho"),
        new(UpscalerScale.Balanced, "Equilibrado"),
        new(UpscalerScale.Quality, "Qualidade"),
        new(UpscalerScale.UltraQuality, "Qualidade ultra"),
        new(UpscalerScale.Native, "Nativo (só anti-aliasing)"),
        new(UpscalerScale.UltraPerformance, "Desempenho ultra"),
    };

    public static readonly Pick<int>[] FrameGen =
    {
        new(0, "Desligado"),
        new(1, "2×"),
        new(2, "3×"),
        new(3, "4×"),
    };

    public static readonly Pick<TextureDetail>[] Textures =
    {
        new(TextureDetail.Full, "Completa"),
        new(TextureDetail.OneDown, "Um nível abaixo"),
        new(TextureDetail.TwoDown, "Dois níveis abaixo"),
    };

    public static readonly Pick<PromptStyle>[] Prompts =
    {
        new(PromptStyle.Auto, "Automático"),
        new(PromptStyle.Keys, "Teclas do PC"),
        new(PromptStyle.Xbox, "Botões Xbox"),
        new(PromptStyle.PlayStation, "Botões PlayStation"),
    };

    public static readonly Pick<string>[] Controls =
    {
        new("auto", "Automático"),
        new("mnk", "Mouse e teclado"),
        new("pad", "Controle"),
    };

    public static readonly Pick<ExtraWatches>[] Extras =
    {
        new(ExtraWatches.None, "Nada"),
        new(ExtraWatches.Performance, "Painel de desempenho"),
        new(ExtraWatches.LogTail, "Log detalhado"),
    };

    public static readonly Pick<LaunchMode>[] Modes =
    {
        new(LaunchMode.Game, "Abrir o jogo"),
        new(LaunchMode.PreloadOnly, "Só preparar shaders"),
    };

    /// <summary>Orçamentos de memória oferecidos, em MB (0 = o do console).</summary>
    public static readonly Pick<int>[] Budgets =
    {
        new(0, "O do console"),
        new(1500, "1500 MB"),
        new(2000, "2000 MB"),
        new(2500, "2500 MB"),
        new(3000, "3000 MB"),
        new(4000, "4000 MB"),
    };
}
