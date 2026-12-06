using System.IO;
using System.Text.Json;

namespace JayLu.Models;

/// <summary>Preferências do próprio programa (não do perfil).</summary>
public sealed class AppConfig
{
    /// <summary>Pasta do runtime, com <c>bin\jaylu.exe</c>.</summary>
    public string RuntimeRoot { get; set; } = string.Empty;

    /// <summary>Repositório de origem do runtime, para a atualização.</summary>
    public string RepoUrl { get; set; } = string.Empty;

    public string GameDir { get; set; } = string.Empty;

    /// <summary>Nome do perfil aberto por último.</summary>
    public string LastProfile { get; set; } = string.Empty;

    public bool SeenWelcome { get; set; }

    static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static string PathFor(string appDir) => System.IO.Path.Combine(appDir, "jaylu.json");

    public static AppConfig Load(string appDir)
    {
        try
        {
            var file = PathFor(appDir);
            if (File.Exists(file))
                return JsonSerializer.Deserialize<AppConfig>(File.ReadAllText(file)) ?? new AppConfig();
        }
        catch (Exception e) when (e is IOException or JsonException)
        {
        }
        return new AppConfig();
    }

    public void Save(string appDir)
    {
        try
        {
            var file = PathFor(appDir);
            var tmp = file + ".new";
            File.WriteAllText(tmp, JsonSerializer.Serialize(this, Json));
            File.Move(tmp, file, overwrite: true);
        }
        catch (IOException)
        {
        }
    }
}
