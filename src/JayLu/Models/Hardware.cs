namespace JayLu.Models;

/// <summary>
/// O que o programa precisa saber da máquina para recomendar um perfil.
/// Lido uma vez, na abertura; nada disso vai para fora do PC.
/// </summary>
public sealed class Hardware
{
    public string GpuName { get; init; } = string.Empty;
    public int GpuVramMb { get; init; }
    public string CpuName { get; init; } = string.Empty;
    public int CpuCores { get; init; }
    public int RamMb { get; init; }
    public string OsVersion { get; init; } = string.Empty;
    public bool HasRayTracing { get; init; }
    public bool NvidiaShaderHeapFixed { get; init; }

    public bool IsNvidia => GpuName.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase)
        || GpuName.Contains("GeForce", StringComparison.OrdinalIgnoreCase)
        || GpuName.Contains("RTX", StringComparison.OrdinalIgnoreCase);

    public bool IsAmd => GpuName.Contains("AMD", StringComparison.OrdinalIgnoreCase)
        || GpuName.Contains("Radeon", StringComparison.OrdinalIgnoreCase);

    /// <summary>Uma linha para o topo do app.</summary>
    public string Summary => string.IsNullOrWhiteSpace(GpuName)
        ? "Placa de vídeo não identificada"
        : $"{GpuName} · {GpuVramMb / 1024.0:0.#} GB · {RamMb / 1024} GB de RAM";
}
