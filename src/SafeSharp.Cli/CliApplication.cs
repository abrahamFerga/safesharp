using System.ComponentModel;
using System.Reflection;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using SafeSharp.Backend.LLVM;
using SafeSharp.Frontend.Roslyn;
using SafeSharp.IR;

namespace SafeSharp.Cli;

internal static class CliApplication
{
    private const int Success = 0;
    private const int SourceRejected = 1;
    private const int InvalidUsage = 2;
    private const int Failure = 3;

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        NewLine = "\n",
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, // Written to a pipe or console, never into HTML.
    };

    public static int Run(string[] args, TextWriter output, TextWriter error)
    {
        switch (args)
        {
            case [] or ["--help"]:
                output.WriteLine(CommandLine.Help);
                return args.Length == 0 ? InvalidUsage : Success;
            case ["--version"]:
                output.WriteLine(typeof(CliApplication).Assembly
                    .GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion);
                return Success;
        }

        CommandLine options;
        try
        {
            options = CommandLine.Parse(args);
        }
        catch (UsageException exception)
        {
            error.WriteLine($"safesharp: {exception.Message}");
            error.WriteLine("Run 'safesharp --help' for usage.");
            return InvalidUsage;
        }

        var (exitCode, diagnostics) = Execute(options);
        Report(options, diagnostics, output, error);
        return exitCode;
    }

    private static (int ExitCode, IReadOnlyList<CompilerDiagnostic> Diagnostics) Execute(CommandLine options)
    {
        IReadOnlyList<CompilerDiagnostic> diagnostics = [];
        (int, IReadOnlyList<CompilerDiagnostic>) Fail(string code, string message) =>
            (Failure, [.. diagnostics, new CompilerDiagnostic(code, DiagnosticSeverity.Error, message, Span: null)]);

        // Held open until the output is published. On Windows, without write or delete sharing, so that no spelling of
        // the output path (\\?\ prefix, short name, hard link) can replace the source. Linux ignores open files when
        // it renames; there Publish compares the output with this file (FileIdentity).
        FileStream source;
        byte[] content;
        try
        {
            source = new FileStream(options.Source, FileMode.Open, FileAccess.Read, FileShare.Read);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return Fail(DiagnosticCodes.SourceUnavailable, exception.Message);
        }

        using var openSource = source;
        try
        {
            content = new byte[source.Length];
            source.ReadExactly(content);
        }
        catch (Exception exception) when (exception is IOException or NotSupportedException or OverflowException)
        {
            return Fail(DiagnosticCodes.SourceUnavailable, exception.Message);
        }

        try
        {
            var result = RoslynFrontend.Compile(options.Source, content);
            diagnostics = result.Diagnostics;
            if (result.Program is not { } program)
            {
                return (SourceRejected, diagnostics);
            }

            Produce(options, program, source);
            return (Success, diagnostics);
        }
        catch (Exception exception) when (exception is ToolchainException or IOException or UnauthorizedAccessException or Win32Exception)
        {
            return Fail(DiagnosticCodes.BackendError, exception.Message);
        }
        catch (Exception exception)
        {
            return Fail(DiagnosticCodes.InternalError, $"internal compiler error: {exception.Message}");
        }
    }

    private static void Produce(CommandLine options, VerifiedMirProgram program, FileStream source)
    {
        switch (options.Command)
        {
            case Command.Check:
                break;

            case Command.EmitMir:
                Publish(options.Output!, source, path => WriteText(path, MirPrinter.Print(program.Program)));
                break;

            case Command.EmitLlvm:
            {
                string module = LlvmEmitter.Emit(program, Path.GetFileName(options.Source), NativeTargets.Host);
                new NativeBackend(NativeToolchain.Locate()).Verify(module);
                Publish(options.Output!, source, path => WriteText(path, module));
                break;
            }

            case Command.Build:
            {
                string module = LlvmEmitter.Emit(program, Path.GetFileName(options.Source), NativeTargets.Host);
                var backend = new NativeBackend(NativeToolchain.Locate());
                Publish(options.Output!, source, path => backend.Build(module, options.Optimization, path));
                break;
            }

            default:
                throw new InvalidOperationException($"Unknown command {options.Command}.");
        }
    }

    private static void WriteText(string path, string content) =>
        File.WriteAllText(path, content, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));

    /// <summary>
    /// Produces the file next to its destination and renames it, so a failure never leaves a partial output. The
    /// destination must not be the open <paramref name="source"/>, and on Linux it must be a regular file if it exists.
    /// </summary>
    internal static void Publish(string destination, FileStream source, Action<string> produce)
    {
        string fullPath = Path.GetFullPath(destination);
        CheckOutput(fullPath, source);
        string temporary = $"{fullPath}.{Guid.NewGuid():N}.tmp";
        try
        {
            produce(temporary);
            CheckOutput(fullPath, source); // The path may name another file by now.
            File.Move(temporary, fullPath, overwrite: true);
        }
        finally
        {
            File.Delete(temporary);
        }
    }

    /// <summary>
    /// On Linux, refuses an output path whose existing file is the source (ADR-0015, "Invariants"): rename(2) replaces
    /// what the path names even while the source is open, and a symbolic link to the source's folder reaches the source.
    /// The path is the one that the rename uses; stat follows every symbolic link in it, so a symbolic link to the source
    /// and a hard link are refused as well. The source is both the open file, which may have moved, and the file that its
    /// path names now, which an editor may have saved by rename meanwhile. The rename would also replace a FIFO, a
    /// socket or a device that the path names, or a link to any node, so an existing output must be a regular file: as
    /// root, -o /dev/null would otherwise replace the device. On a folder the rename fails anyway (EISDIR); the check
    /// refuses it before anything is produced, with the same message as the others. A change between this check and the
    /// rename is not detected. On Windows the open source protects itself; on every other host
    /// <see cref="FileIdentity"/> fails closed.
    /// </summary>
    private static void CheckOutput(string fullPath, FileStream source)
    {
        if (OperatingSystem.IsWindows() || FileIdentity.Describe(fullPath) is not { } output)
        {
            return;
        }

        if (output.Identity == FileIdentity.OfHandle(source.SafeFileHandle) || output.Identity == FileIdentity.OfPath(source.Name))
        {
            throw new IOException($"the output file '{fullPath}' is the source file");
        }

        if (!output.IsRegularFile)
        {
            throw new IOException($"the output file '{fullPath}' exists and is not a regular file");
        }
    }

    private static void Report(
        CommandLine options,
        IReadOnlyList<CompilerDiagnostic> diagnostics,
        TextWriter output,
        TextWriter error)
    {
        if (options.JsonDiagnostics)
        {
            var items = diagnostics.Select(d => new
            {
                d.Code,
                Severity = SeverityName(d),
                d.Message,
                d.Span?.File,
                d.Span?.StartLine,
                d.Span?.StartColumn,
                d.Span?.EndLine,
                d.Span?.EndColumn,
            });
            output.WriteLine(JsonSerializer.Serialize(new { FormatVersion = 1, Diagnostics = items }, JsonOptions));
            return;
        }

        foreach (var diagnostic in diagnostics)
        {
            string location = diagnostic.Span is { } span ? $"{span.File}({span.StartLine},{span.StartColumn}): " : "";
            error.WriteLine($"{location}{SeverityName(diagnostic)} {diagnostic.Code}: {diagnostic.Message}");
        }
    }

    private static string SeverityName(CompilerDiagnostic diagnostic) =>
        diagnostic.Severity == DiagnosticSeverity.Error ? "error" : "warning";
}
