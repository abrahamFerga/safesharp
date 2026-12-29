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

        try
        {
            var options = CommandLine.Parse(args);
            var (exitCode, diagnostics) = Execute(options, output);
            Report(options, diagnostics, output, error);
            return exitCode;
        }
        catch (UsageException exception)
        {
            error.WriteLine($"safesharp: {exception.Message}");
            error.WriteLine("Run 'safesharp --help' for usage.");
            return InvalidUsage;
        }
    }

    /// <exception cref="UsageException">The paths name a source file twice, or the output is one. Nothing was written.</exception>
    private static (int ExitCode, IReadOnlyList<CompilerDiagnostic> Diagnostics) Execute(CommandLine options, TextWriter output)
    {
        IReadOnlyList<CompilerDiagnostic> diagnostics = [];
        (int, IReadOnlyList<CompilerDiagnostic>) Fail(string code, string message) =>
            (Failure, [.. diagnostics, new CompilerDiagnostic(code, DiagnosticSeverity.Error, message, Span: null)]);

        using var sources = new OpenSources();
        var files = new List<SourceFile>();
        try
        {
            var paths = SourcePaths.Expand(options.Sources);
            CommandLine.RequireOtherOutput(options.Output, paths);
            foreach (string path in paths)
            {
                files.Add(new SourceFile(path, sources.Read(path)));
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException or OverflowException)
        {
            return Fail(DiagnosticCodes.SourceUnavailable, exception.Message);
        }

        try
        {
            var result = RoslynFrontend.Compile(files, options.HasPlaces);
            diagnostics = result.Diagnostics;
            if (result.Program is not { } program)
            {
                return (SourceRejected, diagnostics);
            }

            if (ProjectFile.Check(result.CultureUse, result.MainFile!) is { } warning)
            {
                diagnostics = [.. diagnostics, warning];
            }

            Produce(options, program, result, sources.Files, output);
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

    private static void Produce(CommandLine options, VerifiedMirProgram program, FrontendResult result, IReadOnlyList<FileStream> sources, TextWriter output)
    {
        switch (options.Command)
        {
            case Command.Check:
                break;

            case Command.Contracts:
                WriteText(options, sources, output, result.Contracts!.Print());
                break;

            case Command.EmitMir:
                WriteText(options, sources, output, MirPrinter.Print(program.Program));
                break;

            case Command.EmitLlvm:
            {
                string module = LlvmEmitter.Emit(program, Path.GetFileName(result.MainFile!), NativeTargets.Host);
                new NativeBackend(NativeToolchain.Locate()).Verify(module);
                WriteText(options, sources, output, module);
                break;
            }

            case Command.Build:
            {
                string module = LlvmEmitter.Emit(program, Path.GetFileName(result.MainFile!), NativeTargets.Host);
                var backend = new NativeBackend(NativeToolchain.Locate());
                Publish(options.Output!, sources, path => backend.Build(module, options.Optimization, path));
                break;
            }

            default:
                throw new InvalidOperationException($"Unknown command {options.Command}.");
        }
    }

    /// <summary>
    /// Writes the output file or, for <c>-o -</c>, the standard output, which gets the same bytes if it is redirected (see
    /// Program). What it got before an error cannot be taken back. A closed pipe is no error, as for every .NET program
    /// (ADR-0019).
    /// </summary>
    private static void WriteText(CommandLine options, IReadOnlyList<FileStream> sources, TextWriter output, string content)
    {
        if (!options.WritesStandardOutput)
        {
            Publish(options.Output!, sources, path => File.WriteAllText(path, content, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false)));
            return;
        }

        try
        {
            output.Write(content);
            output.Flush(); // Here and not when Program disposes the writer, so that an error becomes a diagnostic.
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new IOException($"cannot write to standard output: {exception.Message}", exception);
        }
    }

    /// <summary>
    /// Produces the file next to its destination and renames it, so a failure never leaves a partial output. The
    /// destination must name a regular file or nothing, and none of the open <paramref name="sources"/>; see
    /// <see cref="OutputPath.Check"/>. The path that is checked is the path that the rename uses.
    /// </summary>
    internal static void Publish(string destination, IReadOnlyList<FileStream> sources, Action<string> produce)
    {
        string fullPath = Path.GetFullPath(destination);
        OutputPath.Check(fullPath, sources);
        string temporary = $"{fullPath}.{Guid.NewGuid():N}.tmp";
        try
        {
            produce(temporary);
            OutputPath.Check(fullPath, sources); // The path may name another file by now.
            File.Move(temporary, fullPath, overwrite: true);
        }
        finally
        {
            File.Delete(temporary);
        }
    }

    /// <summary>For one source.</summary>
    internal static void Publish(string destination, FileStream source, Action<string> produce) => Publish(destination, [source], produce);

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
