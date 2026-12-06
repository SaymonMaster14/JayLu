namespace JayLu.Models;

public enum Tier
{
    /// <summary>Sem placa dedicada ou memória muito curta.</summary>
    Weak,
    /// <summary>6 a 8 GB: funciona, com ajustes.</summary>
    Tight,
    /// <summary>10 a 12 GB: confortável.</summary>
    Good,
    /// <summary>16 GB ou mais: cheio.</summary>
    High,
}

/// <summary>O que este PC aguenta, e por quê.</summary>
public sealed record Recommendation(
    Tier Tier,
    string Headline,
    string Why,
    ConsoleKind Console,
    string Resolution,
    UpscalerKind Upscaler,
    UpscalerScale Scale,
    TextureDetail Texture,
    int StreamBudgetMb,
    int FrameRate,
    bool RayTracing,
    IReadOnlyList<string> Advice);

/// <summary>Regras de recomendação a partir do hardware lido.</summary>
public static class Advisor
{
    public static Recommendation For(Hardware hw)
    {
        var vram = hw.GpuVramMb;
        var advice = new List<string>();

        if (hw.RamMb > 0 && hw.RamMb < 12 * 1024)
            advice.Add("Com menos de 12 GB de RAM, feche o navegador e o Discord antes de abrir. O jogo usa memória emprestada da placa.");

        if (!hw.HasRayTracing)
            advice.Add("A placa não faz ray tracing por hardware: deixe as sombras de ray tracing desligadas.");

        // Sem GPU dedicada (ou pouquíssima memória): o mais leve possível.
        if (vram < 6 * 1024)
        {
            if (vram < 4 * 1024)
                advice.Add("A placa tem menos de 4 GB próprios. Rode em janela 1280 × 720 e feche tudo que usa vídeo.");
            else
                advice.Add("A placa tem pouca memória própria. Rode em janela 1280 × 720 e feche tudo que usa vídeo.");

            return new Recommendation(
                Tier.Weak,
                "Esta máquina está no limite",
                $"{hw.Summary}. Com essa memória de vídeo, o jogo precisa do preset mais leve e de paciência.",
                ConsoleKind.SeriesS, "1280x720", UpscalerKind.Dlss, UpscalerScale.Performance,
                TextureDetail.TwoDown, 1500, 30, RayTracing: false, advice);
        }

        if (vram < 10 * 1024)
        {
            advice.Add("Em 6 a 8 GB, abaixar o detalhe das texturas é o que mais alivia a memória de vídeo.");
            advice.Add("Se travar em perseguição ou chuva, mude o modo do upscaler para Ultra desempenho.");
            return new Recommendation(
                Tier.Tight,
                "Dá para jogar, com ajustes",
                $"{hw.Summary}. Nessa faixa, o preset leve e o upscaler em Desempenho evitam o estouro de memória de vídeo (o famoso 0x887A0005).",
                ConsoleKind.SeriesS, "1280x720", UpscalerKind.Dlss, UpscalerScale.Performance,
                vram >= 7 * 1024 ? TextureDetail.OneDown : TextureDetail.TwoDown, 2500, 60, RayTracing: false, advice);
        }

        if (vram < 15 * 1024)
        {
            advice.Add("10 a 12 GB permitem upscaler em Qualidade e texturas completas.");
            advice.Add("Ray tracing de sombras só se a média passar de 60 fps sem ele.");
            return new Recommendation(
                Tier.Good,
                "Configuração confortável",
                $"{hw.Summary}. Essa memória de vídeo segura o preset do console menor com sobra.",
                ConsoleKind.SeriesS, "1920x1080", UpscalerKind.Dlss, UpscalerScale.Quality,
                TextureDetail.Full, 3000, 60, RayTracing: false, advice);
        }

        advice.Add("Com 16 GB ou mais, upscaler em Qualidade ou Nativo e ray tracing de sombras são possíveis.");
        advice.Add("Se a placa for AMD, o upscaler é o FSR: escolha o preset FSR no perfil.");
        return new Recommendation(
            Tier.High,
            "Preset do console maior",
            $"{hw.Summary}. Dá para usar a saída em 1080p e os orçamentos cheios.",
            ConsoleKind.SeriesX, "1920x1080",
            hw.IsAmd ? UpscalerKind.Fsr : UpscalerKind.Dlss,
            UpscalerScale.Quality, TextureDetail.Full, 0, 60, RayTracing: hw.HasRayTracing, advice);
    }

    /// <summary>Aplica a recomendação a um perfil.</summary>
    public static void Apply(Recommendation r, LaunchProfile p)
    {
        p.Console = r.Console;
        p.Resolution = r.Resolution;
        p.Upscaler = r.Upscaler;
        p.UpscalerScale = r.Scale;
        p.TextureDetail = r.Texture;
        p.StreamBudgetMb = r.StreamBudgetMb;
        p.FrameRate = r.FrameRate;
    }
}
