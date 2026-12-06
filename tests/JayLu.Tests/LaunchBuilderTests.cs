using System.IO;
using JayLu.Models;
using JayLu.Services;
using Xunit;

namespace JayLu.Tests;

/// <summary>Cada teste monta um runtime falso numa pasta temporária.</summary>
public sealed class LaunchBuilderTests : IDisposable
{
    readonly string _root;
    readonly LaunchProfile _profile;

    public LaunchBuilderTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "larp-launcher-tests", Guid.NewGuid().ToString("N"));
        var bin = Path.Combine(_root, "bin");
        var game = Path.Combine(_root, "game");
        Directory.CreateDirectory(Path.Combine(bin, "shader-replace"));
        Directory.CreateDirectory(Path.Combine(bin, "D3D12"));
        Directory.CreateDirectory(bin);
        Directory.CreateDirectory(game);
        File.WriteAllText(Path.Combine(bin, "jaylu.exe"), string.Empty);
        File.WriteAllText(Path.Combine(bin, "D3D12", "D3D12Core.dll"), string.Empty);
        File.WriteAllText(Path.Combine(game, LaunchBuilder.GameExeName), string.Empty);

        _profile = new LaunchProfile
        {
            Name = "teste",
            RuntimeRoot = _root,
            GameDir = game,
            Console = ConsoleKind.SeriesS,
            StreamBudgetMb = 2500,
            Resolution = "1280x720",
            Upscaler = UpscalerKind.Dlss,
        };
    }

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); } catch (IOException) { }
    }

    LaunchBuilder Builder() => new();

    string SettingsPath => Path.Combine(_root, "data", LaunchBuilder.TitleId, "settings.ini");

    [Fact]
    public void O_ambiente_aponta_tudo_para_o_runtime_do_perfil()
    {
        var built = Builder().Build(_profile);

        Assert.Equal(Path.Combine(_root, "bin", "jaylu.exe"), built.Exe);
        Assert.Equal(Path.Combine(_root, "bin"), built.WorkingDirectory);
        Assert.Equal(_profile.GameDir, built.Environment["LARP_GAME_DIR"]);
        Assert.Equal(Path.Combine(_root, "cache"), built.Environment["LARP_CACHE_DIR"]);
        Assert.Equal(Path.Combine(_root, "data"), built.Environment["LARP_DATA_DIR"]);
        Assert.Equal(Path.Combine(_root, "bin", "shader-replace"), built.Environment["LARP_SHADER_REPLACE"]);
    }

    [Fact]
    public void O_cache_fica_na_raiz_do_runtime_e_não_dentro_de_bin()
    {
        // O cache de pipelines já vive em <runtime>\cache: apontar para
        // <runtime>\bin\cache faria o jogo recompilar tudo do zero.
        var cache = Builder().Build(_profile).Environment["LARP_CACHE_DIR"];

        Assert.Equal(Path.Combine(_root, "cache"), cache);
        Assert.DoesNotContain(Path.Combine("bin", "cache"), cache);
    }

    [Fact]
    public void A_linha_de_comando_leva_console_e_orcamento()
    {
        var built = Builder().Build(_profile);

        Assert.Contains("--execute", built.Arguments);
        Assert.Contains("--console series-s", built.Arguments);
        Assert.Contains("--stream-budget 2500", built.Arguments);
    }

    [Fact]
    public void Só_preparar_shaders_omite_execute()
    {
        _profile.Mode = LaunchMode.PreloadOnly;
        Assert.DoesNotContain("--execute", Builder().Build(_profile).Arguments);
    }

    [Fact]
    public void Sem_orcamento_a_opção_não_aparece()
    {
        _profile.StreamBudgetMb = 0;
        Assert.DoesNotContain("--stream-budget", Builder().Build(_profile).Arguments);
    }

    [Fact]
    public void O_settings_ini_nasce_com_os_valores_do_perfil()
    {
        Builder().Build(_profile);

        var text = File.ReadAllText(SettingsPath);
        Assert.Contains("resolution = 1280x720", text);
        Assert.Contains("upscaler = dlss", text);
        Assert.Contains("upscaler_mode = performance", text);
        Assert.Contains("[picture]", text);
    }

    [Fact]
    public void Linhas_que_o_perfil_não_cita_ficam_como_estão()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath)!);
        File.WriteAllText(SettingsPath,
            "; comentário do usuário\n[picture]\ngamma = 21\nmotion_blur = 0\n\n[untested]\nwater_quality = low\n");

        Builder().Build(_profile);

        var text = File.ReadAllText(SettingsPath);
        Assert.Contains("; comentário do usuário", text);
        Assert.Contains("gamma = 21", text);
        Assert.Contains("motion_blur = 0", text);
        Assert.Contains("water_quality = low", text);
        Assert.Contains("resolution = 1280x720", text);
    }

    [Fact]
    public void Uma_chave_existente_é_trocada_no_lugar_e_não_duplicada()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath)!);
        File.WriteAllText(SettingsPath, "[picture]\nresolution = 1920x1080\nframe_rate = 30\n");

        Builder().Build(_profile);

        var text = File.ReadAllText(SettingsPath);
        Assert.Equal(1, Occurrences(text, "resolution ="));
        Assert.Contains("resolution = 1280x720", text);
        Assert.DoesNotContain("1920x1080", text);
    }

    [Fact]
    public void Textura_vinda_de_outra_seção_é_escrita_na_seção_do_perfil_e_a_outra_fica()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath)!);
        File.WriteAllText(SettingsPath, "[untested]\ntexture_detail = full\n\n[picture]\n");

        Builder().Build(_profile);

        var text = File.ReadAllText(SettingsPath);
        var pictureAt = text.IndexOf("[picture]", StringComparison.Ordinal);
        Assert.True(pictureAt >= 0);
        // A cópia do usuário fica onde estava; a do perfil vale porque o larp
        // lê a última ocorrência.
        Assert.Contains("texture_detail = full", text[..pictureAt]);
        Assert.Contains("texture_detail = 1 level down", text[pictureAt..]);
        Assert.Equal(2, Occurrences(text, "texture_detail ="));
    }

    [Fact]
    public void As_qualidades_do_perfil_vão_para_a_seção_untested()
    {
        _profile.Quality["water_quality"] = "ultra";
        _profile.Quality["rt_directional_shadows"] = "high";
        _profile.Quality["rt_local_shadows"] = "low";
        Builder().Build(_profile);

        var text = File.ReadAllText(SettingsPath);
        var untestedAt = text.IndexOf("[untested]", StringComparison.Ordinal);
        Assert.True(untestedAt >= 0);
        Assert.Contains("water_quality = ultra", text[untestedAt..]);
        Assert.Contains("rt_directional_shadows = high", text[untestedAt..]);
        Assert.Contains("rt_local_shadows = low", text[untestedAt..]);
    }

    [Fact]
    public void Chaves_de_qualidade_usam_valores_aceitos_pelo_motor()
    {
        var map = LaunchBuilder.QualityKeys.ToDictionary(k => k.Key, k => k.Values);
        Assert.Equal(new[] { "low", "medium", "high", "ultra" }, map["rt_directional_shadows"]);
        Assert.Equal(new[] { "low", "medium", "high", "ultra" }, map["rt_local_shadows"]);
        Assert.Equal(new[] { "0", "1", "2", "3" }, map["graphics_quality_preset"]);
        Assert.Contains("0.75", map["grass_lod"]);
        Assert.Contains("1", map["lod_scale"]);
        Assert.Equal(new[] { "off", "on" }, map["vrs_enabled"]);
    }

    [Fact]
    public void Não_gravar_deixa_o_settings_ini_intacto()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath)!);
        File.WriteAllText(SettingsPath, "[picture]\nresolution = 3840x2160\n");
        _profile.WriteSettingsIni = false;

        Builder().Build(_profile);

        Assert.Contains("3840x2160", File.ReadAllText(SettingsPath));
    }

    [Fact]
    public void Pular_intro_e_desligar_o_watchdog_vão_ao_ambiente()
    {
        _profile.SkipIntro = true;
        _profile.StopTitleWatchdog = true;

        var env = Builder().Build(_profile).Environment;

        Assert.Equal("1", env["LARP_SKIP_INTRO"]);
        Assert.Equal("0", env["LARP_TITLE_WATCHDOG"]);
    }

    [Fact]
    public void Sem_pular_intro_as_variáveis_não_aparecem()
    {
        var env = Builder().Build(_profile).Environment;

        Assert.False(env.ContainsKey("LARP_SKIP_INTRO"));
        Assert.False(env.ContainsKey("LARP_TITLE_WATCHDOG"));
    }

    [Fact]
    public void Sem_shader_replace_o_perfil_é_recusado_antes_de_abrir()
    {
        Directory.Delete(Path.Combine(_root, "bin", "shader-replace"), recursive: true);
        Assert.Throws<InvalidOperationException>(() => Builder().Build(_profile));
    }

    [Fact]
    public void Sem_o_agility_sdk_o_perfil_é_recusado()
    {
        File.Delete(Path.Combine(_root, "bin", "D3D12", "D3D12Core.dll"));
        Assert.Throws<InvalidOperationException>(() => Builder().Build(_profile));
    }

    [Fact]
    public void Aceita_bin_larp_exe_sem_precisar_renomear_para_jaylu_exe()
    {
        var bin = Path.Combine(_root, "bin");
        File.Delete(Path.Combine(bin, "jaylu.exe"));
        File.WriteAllText(Path.Combine(bin, "larp.exe"), string.Empty);

        var built = Builder().Build(_profile);

        Assert.Equal(Path.Combine(bin, "larp.exe"), built.Exe);
        Assert.Equal(bin, built.WorkingDirectory);
        Assert.Equal(Path.Combine(_root, "cache"), built.Environment["LARP_CACHE_DIR"]);
    }

    [Fact]
    public void Aceita_pasta_extraida_da_release_oficial_do_larp_sem_subpasta_bin()
    {
        var flat = Path.Combine(_root, "larp-release");
        Directory.CreateDirectory(Path.Combine(flat, "shader-replace"));
        Directory.CreateDirectory(Path.Combine(flat, "D3D12"));
        File.WriteAllText(Path.Combine(flat, "larp.exe"), string.Empty);
        File.WriteAllText(Path.Combine(flat, "D3D12", "D3D12Core.dll"), string.Empty);

        _profile.RuntimeRoot = flat;
        var built = Builder().Build(_profile);

        Assert.Equal(Path.Combine(flat, "larp.exe"), built.Exe);
        Assert.Equal(flat, built.WorkingDirectory);
        Assert.Equal(Path.Combine(flat, "shader-replace"), built.Environment["LARP_SHADER_REPLACE"]);
        Assert.Equal(Path.Combine(flat, "cache"), built.Environment["LARP_CACHE_DIR"]);
    }

    [Fact]
    public void Apontar_direto_para_a_subpasta_bin_mantem_cache_e_data_na_pasta_pai()
    {
        var bin = Path.Combine(_root, "bin");
        File.Delete(Path.Combine(bin, "jaylu.exe"));
        File.WriteAllText(Path.Combine(bin, "larp.exe"), string.Empty);

        _profile.RuntimeRoot = bin;
        var built = Builder().Build(_profile);

        Assert.Equal(Path.Combine(bin, "larp.exe"), built.Exe);
        Assert.Equal(bin, built.WorkingDirectory);
        Assert.Equal(Path.Combine(_root, "cache"), built.Environment["LARP_CACHE_DIR"]);
        Assert.Equal(Path.Combine(_root, "data"), built.Environment["LARP_DATA_DIR"]);
    }

    static int Occurrences(string text, string needle)
    {
        int n = 0, at = 0;
        while ((at = text.IndexOf(needle, at, StringComparison.Ordinal)) >= 0) { n++; at += needle.Length; }
        return n;
    }
}
