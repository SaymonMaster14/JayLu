using JayLu.Models;
using Xunit;

namespace JayLu.Tests;

public sealed class LaunchProfileTests
{
    [Fact]
    public void Um_perfil_que_foi_e_voltou_guarda_os_valores()
    {
        var p = new LaunchProfile
        {
            Name = "Série S — jogar",
            RuntimeRoot = @"C:\JayLu\runtime",
            GameDir = @"C:\JayLu\game",
            Console = ConsoleKind.SeriesS,
            Resolution = "1664x936",
            UpscalerScale = UpscalerScale.Quality,
            FrameGeneration = 2,
            Extras = ExtraWatches.LogTail,
            Quality = { ["water_quality"] = "high" },
        };

        var back = LaunchProfile.FromJson(p.ToJson())!;

        Assert.Equal(p.Name, back.Name);
        Assert.Equal(p.Resolution, back.Resolution);
        Assert.Equal(UpscalerScale.Quality, back.UpscalerScale);
        Assert.Equal(2, back.FrameGeneration);
        Assert.Equal(ExtraWatches.LogTail, back.Extras);
        Assert.Equal("high", back.Quality["water_quality"]);
    }

    [Fact]
    public void O_json_sai_com_acento_legível()
    {
        Assert.Contains("Série", new LaunchProfile { Name = "Série S" }.ToJson());
    }

    [Fact]
    public void Uma_versão_desconhecida_é_recusada()
    {
        Assert.Null(LaunchProfile.FromJson("""{ "SchemaVersion": 99, "Name": "x" }"""));
        Assert.Null(LaunchProfile.FromJson("não é json"));
    }

    [Theory]
    [InlineData("a/b:c", "a_b_c.jaylu-profile")]
    [InlineData("  nome  ", "nome.jaylu-profile")]
    [InlineData("", "perfil.jaylu-profile")]
    public void O_nome_do_arquivo_é_seguro(string name, string expected) =>
        Assert.Equal(expected, LaunchProfile.FileNameFor(name));

    [Fact]
    public void Um_perfil_vazio_diz_o_que_falta()
    {
        var problems = new LaunchProfile().Problems();
        Assert.Equal(2, problems.Count);
        Assert.Contains(problems, p => p.Contains("runtime", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(problems, p => p.Contains("jogo", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Clonar_troca_o_nome_e_é_independente()
    {
        var original = new LaunchProfile { Name = "a", Resolution = "1280x720", Quality = { ["x"] = "low" } };
        var copy = original.Clone("b");

        copy.Resolution = "640x360";
        copy.Quality["y"] = "high";

        Assert.Equal("b", copy.Name);
        Assert.Equal("1280x720", original.Resolution);
        Assert.False(original.Quality.ContainsKey("y"));
    }
}
