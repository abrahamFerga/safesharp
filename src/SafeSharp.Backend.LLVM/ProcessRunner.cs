using System.Diagnostics;
using System.Text;

namespace SafeSharp.Backend.LLVM;

public sealed record ProcessResult(int ExitCode, string StandardOutput, string StandardError, bool TimedOut)
{
    public bool Succeeded => !TimedOut && ExitCode == 0;

    public string AllOutput => $"{StandardOutput}{StandardError}".Trim();
}

/// <summary>Runs a process without a shell, with captured output and a bounded lifetime.</summary>
public static class ProcessRunner
{
    /// <summary>Time to collect remaining output after a timeout.</summary>
    private static readonly TimeSpan DrainTimeout = TimeSpan.FromSeconds(5);

    /// <param name="outputEncoding">Encoding of both output streams; the console encoding if null.</param>
    /// <param name="input">What the process can read from its standard input.</param>
    public static ProcessResult Run(
        string fileName,
        IEnumerable<string> arguments,
        TimeSpan timeout,
        string? workingDirectory = null,
        Action<IDictionary<string, string?>>? configureEnvironment = null,
        Encoding? outputEncoding = null,
        byte[]? input = null)
    {
        var startInfo = new ProcessStartInfo(fileName)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = outputEncoding,
            StandardErrorEncoding = outputEncoding,
            WorkingDirectory = workingDirectory ?? "",
        };
        foreach (string argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        configureEnvironment?.Invoke(startInfo.Environment);

        var clock = Stopwatch.StartNew();
        using var process = Process.Start(startInfo)
            ?? throw new InvalidOperationException($"Could not start '{fileName}'.");
        var written = WriteInput(process.StandardInput.BaseStream, input);
        var output = ReadToEnd(process.StandardOutput);
        var error = ReadToEnd(process.StandardError);

        // A descendant can keep the pipes open after the process exits, so reading to the end is bounded as well.
        bool exited = process.WaitForExit(timeout);
        var remaining = timeout - clock.Elapsed;
        bool completed = exited && Task.WaitAll([written, output, error], remaining > TimeSpan.Zero ? remaining : TimeSpan.Zero);
        if (!completed)
        {
            process.Kill(entireProcessTree: true);
            process.WaitForExit(DrainTimeout);
            Task.WaitAll([written, output, error], DrainTimeout);
        }

        return new ProcessResult(
            process.HasExited ? process.ExitCode : -1,
            output.IsCompletedSuccessfully ? output.Result : "",
            error.IsCompletedSuccessfully ? error.Result : "",
            TimedOut: !completed);
    }

    private static Task WriteInput(Stream stream, byte[]? input)
    {
        if (input is null or [])
        {
            stream.Close();
            return Task.CompletedTask;
        }

        return Task.Factory.StartNew(
            () =>
            {
                try
                {
                    using (stream)
                    {
                        stream.Write(input);
                    }
                }
                catch (IOException)
                {
                    // The process ended without reading everything.
                }
            },
            CancellationToken.None,
            TaskCreationOptions.LongRunning,
            TaskScheduler.Default);
    }

    /// <summary>
    /// Reads on a dedicated thread. On a busy thread pool the read might not even start within the time limit, and a
    /// process that finished would be reported as timed out.
    /// </summary>
    private static Task<string> ReadToEnd(StreamReader reader) =>
        Task.Factory.StartNew(reader.ReadToEnd, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
}
