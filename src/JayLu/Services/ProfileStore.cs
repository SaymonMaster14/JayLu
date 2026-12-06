using System.IO;
using JayLu.Models;

namespace JayLu.Services;

public sealed record ProfileEntry(string FilePath, LaunchProfile Profile);

/// <summary>Leitura, escrita e acompanhamento da pasta <c>profiles\</c>.</summary>
public sealed class ProfileStore
{
    public string Folder { get; }

    public ProfileStore(string folder)
    {
        Folder = folder;
        Directory.CreateDirectory(folder);
    }

    public IEnumerable<ProfileEntry> Load()
    {
        foreach (var file in Directory.EnumerateFiles(Folder, "*" + LaunchProfile.Extension))
        {
            LaunchProfile? p = null;
            try
            {
                p = LaunchProfile.FromJson(File.ReadAllText(file));
            }
            catch (IOException)
            {
            }

            if (p is not null)
                yield return new ProfileEntry(file, p);
        }
    }

    /// <summary>Grava o perfil; devolve o arquivo usado.</summary>
    public string Save(ProfileEntry entry)
    {
        entry.Profile.UpdatedUtc = DateTime.UtcNow;
        var text = entry.Profile.ToJson();
        var tmp = entry.FilePath + ".new";
        File.WriteAllText(tmp, text);
        File.Move(tmp, entry.FilePath, overwrite: true);
        return entry.FilePath;
    }

    public string SaveAsNew(LaunchProfile profile) => Save(new ProfileEntry(UniquePath(profile.Name), profile));

    public string UniquePath(string name)
    {
        var stem = Path.GetFileNameWithoutExtension(LaunchProfile.FileNameFor(name));
        var path = Path.Combine(Folder, stem + LaunchProfile.Extension);
        for (int n = 2; File.Exists(path); n++)
            path = Path.Combine(Folder, $"{stem} {n}{LaunchProfile.Extension}");
        return path;
    }

    /// <summary>
    /// Grava com o nome do arquivo seguindo o nome do perfil. Um destino
    /// diferente move o perfil em vez de deixar o arquivo antigo para trás.
    /// </summary>
    public ProfileEntry SaveNamed(ProfileEntry entry)
    {
        var target = Path.Combine(Folder, LaunchProfile.FileNameFor(entry.Profile.Name));
        if (string.Equals(target, entry.FilePath, StringComparison.OrdinalIgnoreCase))
        {
            Save(entry);
            return entry;
        }

        var moved = new ProfileEntry(UniquePath(entry.Profile.Name), entry.Profile);
        Save(moved);
        File.Delete(entry.FilePath);
        return moved;
    }

    public void Delete(ProfileEntry entry) => File.Delete(entry.FilePath);

    /// <summary>Perfis inexistentes na primeira execução: um por console.</summary>
    public void SeedIfEmpty(string runtimeRoot, string gameDir)
    {
        if (Directory.EnumerateFiles(Folder, "*" + LaunchProfile.Extension).Any())
            return;

        SaveAsNew(new LaunchProfile
        {
            Name = "Série S — 8 GB de VRAM",
            Note = "Série S reduz os orçamentos de memória e não abre ray tracing tão adiante. É o perfil para 8 a 12 GB.",
            RuntimeRoot = runtimeRoot,
            GameDir = gameDir,
            Console = ConsoleKind.SeriesS,
            StreamBudgetMb = 2500,
            Resolution = "1280x720",
            Upscaler = UpscalerKind.Dlss,
            UpscalerScale = UpscalerScale.Performance,
            TextureDetail = TextureDetail.OneDown,
        });

        SaveAsNew(new LaunchProfile
        {
            Name = "Série X — 16 GB de VRAM",
            Note = "Série X mantém os orçamentos cheios do console e 4K de saída. Pediria 16 GB de VRAM.",
            RuntimeRoot = runtimeRoot,
            GameDir = gameDir,
            Console = ConsoleKind.SeriesX,
            StreamBudgetMb = 0,
            Resolution = "1920x1080",
            Upscaler = UpscalerKind.Dlss,
            UpscalerScale = UpscalerScale.Quality,
            TextureDetail = TextureDetail.Full,
        });
    }
}
