using System.Diagnostics;
using System.IO;
using System.Text;
using JayLu.Models;

namespace JayLu.Services;

/// <summary>
/// Mantém a pasta de runtime atualizada a partir do repositório oficial:
/// clona na primeira vez, depois `git fetch` + `git pull`, e compila.
///
/// Nada é sobrescrito sem verificação: o binário em uso é copiado para
/// <c>jaylu.exe.anterior</c> antes da troca, e a troca só acontece se a
/// compilação terminar bem.
/// </summary>
public sealed class Updater
{
    public const string DefaultRepo = "https://github.com/SaymonMaster14/larp.git";

    readonly Action<string> _log;
    public Updater(Action<string> log) => _log = log;

    /// <summary>Onde o código-fonte é mantido, ao lado do app.</summary>
    public static string SourceDir(string runtimeRoot) => Path.Combine(runtimeRoot, "source");

    public sealed record Result(bool Changed, string Commit, string? Error);

    /// <summary>Clona ou atualiza o código. Devolve o commit atual.</summary>
    public Result Sync(string runtimeRoot, string repoUrl)
    {
        var dir = SourceDir(runtimeRoot);
        var url = string.IsNullOrWhiteSpace(repoUrl) ? DefaultRepo : repoUrl.Trim();

        if (!Directory.Exists(Path.Combine(dir, ".git")))
        {
            Directory.CreateDirectory(dir);
            _log($"Clonando {url} …");
            if (!Run("git", $"clone --depth 1 \"{url}\" \"{dir}\"", Path.GetDirectoryName(dir)!, out var cloneError))
                return new Result(false, string.Empty, $"clonagem falhou: {cloneError}");
        }
        else
        {
            _log("Buscando atualizações …");
            if (!Run("git", "fetch --depth 1 origin", dir, out var fetchError))
                return new Result(false, string.Empty, $"git fetch falhou: {fetchError}");
            if (!Run("git", "reset --hard origin/HEAD", dir, out var resetError))
                return new Result(false, string.Empty, $"git reset falhou: {resetError}");
        }

        var head = Capture("git", "rev-parse --short HEAD", dir);
        return new Result(true, head, null);
    }

    /// <summary>Compila o código sincronizado; o exe fica em <c>target\release</c>.</summary>
    public bool Build(string runtimeRoot, out string output)
    {
        var dir = SourceDir(runtimeRoot);
        var toolchain = Toolchain(dir);
        var env = new Dictionary<string, string> { ["RUSTUP_TOOLCHAIN"] = toolchain };
        _log($"Compilando (toolchain {toolchain}); a primeira vez leva alguns minutos …");

        var ok = Run("cargo", "build --release -p larp", dir, out output, env, TimeSpan.FromMinutes(60));
        return ok && BuiltExe(dir) is not null;
    }

    /// <summary>O exe produzido pela compilação: jaylu.exe, ou o nome antigo.</summary>
    public static string? BuiltExe(string sourceDir)
    {
        foreach (var name in new[] { "jaylu.exe", "larp.exe" })
        {
            var path = Path.Combine(sourceDir, "target", "release", name);
            if (File.Exists(path)) return path;
        }
        return null;
    }

    static string TargetBinDir(string runtimeRoot)
    {
        var bin = Path.Combine(runtimeRoot, "bin");
        if (LaunchProfile.HasEngineExe(bin)) return bin;
        if (LaunchProfile.HasEngineExe(runtimeRoot)) return runtimeRoot;
        return bin;
    }

    static string TargetExe(string runtimeRoot)
    {
        var binDir = TargetBinDir(runtimeRoot);
        return LaunchProfile.ResolveEngineExe(binDir) ?? Path.Combine(binDir, "larp.exe");
    }

    /// <summary>Instala o binário compilado no runtime, guardando o anterior.</summary>
    public bool Install(string runtimeRoot, out string output)
    {
        var from = BuiltExe(SourceDir(runtimeRoot));
        var binDir = TargetBinDir(runtimeRoot);
        var to = TargetExe(runtimeRoot);
        var previous = to + ".anterior";
        output = string.Empty;

        if (from is null)
        {
            output = "o binário compilado não existe";
            return false;
        }

        try
        {
            Directory.CreateDirectory(binDir);
            if (File.Exists(to)) File.Copy(to, previous, overwrite: true);
            File.Copy(from, to, overwrite: true);
            // Se o runtime mantém ambos jaylu.exe e larp.exe lado a lado, atualiza o segundo também.
            var sibling = Path.Combine(
                binDir,
                Path.GetFileName(to).Equals("jaylu.exe", StringComparison.OrdinalIgnoreCase) ? "larp.exe" : "jaylu.exe");
            if (File.Exists(sibling))
                File.Copy(from, sibling, overwrite: true);
        }
        catch (IOException e)
        {
            output = $"não foi possível trocar o binário (o jogo está aberto?): {e.Message}";
            return false;
        }

        // Os shaders de substituição compilam junto; copiá-los mantém o build coerente.
        var shadersFrom = Path.Combine(SourceDir(runtimeRoot), "target", "shader-replace");
        var shadersTo = Path.Combine(binDir, "shader-replace");
        if (Directory.Exists(shadersFrom))
        {
            try
            {
                if (Directory.Exists(shadersTo)) Directory.Delete(shadersTo, recursive: true);
                Copy(shadersFrom, shadersTo);
            }
            catch (IOException e)
            {
                output = $"binário trocado, mas os shaders não: {e.Message}";
                return true;
            }
        }
        return true;
    }

    /// <summary>Volta ao binário anterior.</summary>
    public bool Rollback(string runtimeRoot, out string output)
    {
        var to = TargetExe(runtimeRoot);
        var previous = to + ".anterior";
        output = string.Empty;
        if (!File.Exists(previous))
        {
            output = "não há binário anterior guardado";
            return false;
        }
        try
        {
            File.Copy(previous, to, overwrite: true);
            return true;
        }
        catch (IOException e)
        {
            output = e.Message;
            return false;
        }
    }

    static void Copy(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (var file in Directory.EnumerateFiles(from))
            File.Copy(file, Path.Combine(to, Path.GetFileName(file)), overwrite: true);
        foreach (var dir in Directory.EnumerateDirectories(from))
            Copy(dir, Path.Combine(to, Path.GetFileName(dir)));
    }

    /// <summary>A toolchain que o repositório pede (rust-toolchain.toml), senão a estável.</summary>
    static string Toolchain(string dir)
    {
        var file = Path.Combine(dir, "rust-toolchain.toml");
        if (!File.Exists(file)) return "stable";
        foreach (var line in File.ReadAllLines(file))
        {
            var t = line.Trim();
            if (!t.StartsWith("channel", StringComparison.OrdinalIgnoreCase)) continue;
            var eq = t.IndexOf('=');
            if (eq < 0) continue;
            return t[(eq + 1)..].Trim().Trim('"', '\'');
        }
        return "stable";
    }

    static bool Run(string exe, string args, string cwd, out string output, IDictionary<string, string>? env = null, TimeSpan? timeout = null)
    {
        output = string.Empty;
        try
        {
            var info = new ProcessStartInfo(exe, args)
            {
                WorkingDirectory = cwd,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };
            if (env is not null)
                foreach (var (k, v) in env) info.Environment[k] = v;

            using var process = Process.Start(info)!;
            var err = new StringBuilder();
            var stdout = new StringBuilder();
            process.OutputDataReceived += (_, e) => { if (e.Data is not null) stdout.AppendLine(e.Data); };
            process.ErrorDataReceived += (_, e) => { if (e.Data is not null) err.AppendLine(e.Data); };
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();

            var limit = timeout ?? TimeSpan.FromMinutes(5);
            if (!process.WaitForExit((int)limit.TotalMilliseconds))
            {
                try { process.Kill(entireProcessTree: true); } catch (InvalidOperationException) { }
                output = "tempo esgotado";
                return false;
            }

            output = (err.ToString() + stdout.ToString()).Trim();
            return process.ExitCode == 0;
        }
        catch (Exception e) when (e is IOException or System.ComponentModel.Win32Exception)
        {
            output = e.Message;
            return false;
        }
    }

    static string Capture(string exe, string args, string cwd) =>
        Run(exe, args, cwd, out var text) ? text.Trim() : string.Empty;

    /// <summary>O git está instalado e acessível?</summary>
    public static bool GitAvailable()
    {
        try
        {
            using var p = Process.Start(new ProcessStartInfo("git", "--version")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            })!;
            p.WaitForExit(5000);
            return p.ExitCode == 0;
        }
        catch (Exception e) when (e is IOException or System.ComponentModel.Win32Exception)
        {
            return false;
        }
    }
}
