using System.Diagnostics;
using System.IO;
using System.Threading;
using JayLu.Models;

namespace JayLu.Services;

/// <summary>
/// Um lançamento em andamento: as linhas que o jogo escreve e o processo.
///
/// O larp escreve o log no stderr e estoura se o destino fecha ("failed
/// printing to stderr: O pipe está sendo fechado"). Por isso o destino é um
/// arquivo, lido aqui por um tique: nenhum pipe pode fechar debaixo do jogo.
/// </summary>
public sealed class GameSession : IDisposable
{
    readonly Process _process;
    readonly StreamWriter? _log;
    readonly List<string> _lines = new();
    readonly CancellationTokenSource _stop = new();
    long _read;

    public event Action<string>? Line;
    public event Action<int>? Exited;

    public string LogPath { get; }
    public bool Running => !_process.HasExited;
    public int LastExitCode { get; private set; }

    GameSession(Process process, string logPath, StreamWriter? log)
    {
        _process = process;
        LogPath = logPath;
        _log = log;
        _process.EnableRaisingEvents = true;
        _process.Exited += (_, _) =>
        {
            LastExitCode = _process.ExitCode;
            Push($"— o processo terminou com o código {LastExitCode}");
            try { Exited?.Invoke(LastExitCode); } catch (InvalidOperationException) { }
        };
    }

    public IReadOnlyList<string> Lines
    {
        get { lock (_lines) return _lines.ToArray(); }
    }

    void Push(string? line)
    {
        if (line is null) return;
        lock (_lines)
        {
            _lines.Add(line);
            if (_lines.Count > 4000) _lines.RemoveRange(0, 1000);
        }
        _log?.WriteLine(line);
        Line?.Invoke(line);
    }

    /// <summary>Passa a acompanhar <paramref name="path"/>, que o jogo escreve (stderr).</summary>
    public void Watch(string path)
    {
        var thread = new Thread(() => Follow(path, _stop.Token))
        {
            IsBackground = true,
            Name = "log-follow",
        };
        thread.Start();
    }

    void Follow(string path, CancellationToken token)
    {
        while (!token.IsCancellationRequested && !_process.HasExited)
        {
            Thread.Sleep(250);
            try
            {
                if (!File.Exists(path)) continue;
                using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                if (stream.Length <= _read) continue;
                stream.Seek(_read, SeekOrigin.Begin);
                using var reader = new StreamReader(stream);
                while (reader.ReadLine() is { } line)
                {
                    _read = stream.Position;
                    Push(line);
                }
            }
            catch (IOException)
            {
                // arquivo em uso ou trocado: tenta no próximo tique
            }
        }

        // O que ficou escrito depois da saída.
        try
        {
            if (!File.Exists(path)) return;
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            if (stream.Length <= _read) return;
            stream.Seek(_read, SeekOrigin.Begin);
            using var reader = new StreamReader(stream);
            while (reader.ReadLine() is { } line) Push(line);
        }
        catch (IOException)
        {
        }
    }

    public void Stop()
    {
        if (!_process.HasExited)
            _process.Kill(entireProcessTree: true);
    }

    public static GameSession Start(LaunchBuilder.Built built, string launchLogPath, string stderrPath)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(launchLogPath)!);
        Directory.CreateDirectory(Path.GetDirectoryName(stderrPath)!);

        var log = new StreamWriter(launchLogPath, append: false) { AutoFlush = true };

        var info = new ProcessStartInfo(built.Exe)
        {
            Arguments = built.Arguments,
            WorkingDirectory = built.WorkingDirectory,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        foreach (var (k, v) in built.Environment)
            info.Environment[k] = v;

        // A camada escreve o próprio log neste arquivo (`LARP_LOG_FILE`, o
        // larp com o fix): nenhum pipe pode fechar debaixo das threads de
        // pipeline, e a janela de log pode abrir e fechar à vontade.
        info.Environment["LARP_LOG_FILE"] = stderrPath;

        var session = new GameSession(Process.Start(info)!, launchLogPath, log);
        session.Watch(stderrPath);
        return session;
    }

    public void Dispose()
    {
        _stop.Cancel();
        _log?.Dispose();
        _process.Dispose();
    }

    /// <summary>
    /// Pipelines ainda na fila, do modelo de log do larp
    /// ("dropped per frame: 0 without a host pipeline (51041 being made)").
    /// O contador "51443 / 60621" só existe no overlay da janela do jogo.
    /// </summary>
    public static int? PipelinesQueued(string line)
    {
        var marker = "being made)";
        var at = line.IndexOf(marker, StringComparison.Ordinal);
        if (at < 0) return null;
        var open = line.LastIndexOf('(', at);
        if (open < 0) return null;
        var digits = line[(open + 1)..at].Trim();
        return int.TryParse(digits, out var n) ? n : null;
    }
}
