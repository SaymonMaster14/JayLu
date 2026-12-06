using System.IO;
using JayLu.Models;

namespace JayLu.Services;

/// <summary>
/// O <c>launcher.json</c> que fica em <c>bin\</c>: assim o perfil pode apontar
/// para um runtime cujo <c>D3D12Core.DLL</c> já tem o profile de shader heap
/// vindo do <c>nv-profile</c>, e o jogo herda.
/// </summary>
public static class RuntimeConfig
{
    sealed class Wire
    {
        public string? Profile { get; set; }
        public string? PatchedUtc { get; set; }
    }

    public static string PathFor(string bin) => Path.Combine(bin, "launcher.json");

    public static string? Read(string bin)
    {
        try
        {
            var f = PathFor(bin);
            if (!File.Exists(f)) return null;
            using var doc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(f));
            return doc.RootElement.TryGetProperty("profile", out var p) ? p.GetString() : null;
        }
        catch (Exception e) when (e is IOException or System.Text.Json.JsonException)
        {
            return null;
        }
    }

    public static void Write(string bin, string? profile)
    {
        var file = PathFor(bin);
        var text = System.Text.Json.JsonSerializer.Serialize(new Wire
        {
            Profile = profile,
            PatchedUtc = DateTime.UtcNow.ToString("O"),
        }, new System.Text.Json.JsonSerializerOptions { WriteIndented = true });
        var tmp = file + ".new";
        File.WriteAllText(tmp, text);
        File.Move(tmp, file, overwrite: true);
    }
}
