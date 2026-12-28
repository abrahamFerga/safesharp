using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using SafeSharp.Backend.LLVM;
using SafeSharp.Cli;

namespace SafeSharp.IntegrationTests;

internal sealed class TempDirectory : IDisposable
{
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("safesharp-test-");

    public string Root => _directory.FullName;

    public string PathOf(string name) => Path.Combine(Root, name);

    public string Write(string name, string content)
    {
        string path = PathOf(name);
        File.WriteAllText(path, content);
        return path;
    }

    /// <summary>On a busy machine, Windows can keep the file of a program open for a moment after the program ended.</summary>
    public void Dispose()
    {
        for (int attempt = 1; ; attempt++)
        {
            try
            {
                _directory.Delete(recursive: true);
                return;
            }
            catch (Exception exception) when (attempt < 50 && exception is IOException or UnauthorizedAccessException)
            {
                Thread.Sleep(100);
            }
        }
    }
}

internal static class SafeSharpCli
{
    public static readonly string Executable = Path.Combine(AppContext.BaseDirectory, HostTarget.Executable("safesharp"));

    /// <summary>
    /// The same entry point without a new process. Starting one costs most of a second, because Roslyn is compiled just
    /// in time, so tests that build many programs use this; tests of the command line itself use <see cref="Run(string[])"/>.
    /// </summary>
    public static ProcessResult RunInProcess(params string[] arguments)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        int exitCode = CliApplication.Run(arguments, output, error);
        return new ProcessResult(exitCode, output.ToString(), error.ToString(), TimedOut: false);
    }

    /// <summary>Runs the command line as a separate process, as a user would.</summary>
    public static ProcessResult Run(params string[] arguments) => Run(null, arguments);

    public static ProcessResult Run(Action<IDictionary<string, string?>>? configureEnvironment, params string[] arguments) =>
        Run(null, configureEnvironment, arguments);

    public static ProcessResult RunIn(string workingDirectory, params string[] arguments) =>
        Run(workingDirectory, null, arguments);

    public static ProcessResult RunIn(
        string workingDirectory,
        Action<IDictionary<string, string?>> configureEnvironment,
        params string[] arguments) =>
        Run(workingDirectory, configureEnvironment, arguments);

    /// <summary>Runs <c>safesharp</c> with these arguments in the host's shell, which can redirect its output.</summary>
    public static ProcessResult RunInShell(string workingDirectory, string arguments)
    {
        var (shell, command) = HostTarget.Shell($"safesharp {arguments}");
        return ProcessRunner.Run(
            shell,
            command,
            TimeSpan.FromMinutes(2),
            workingDirectory,
            e => e["PATH"] = $"{AppContext.BaseDirectory}{Path.PathSeparator}{e["PATH"]}",
            new UTF8Encoding(false));
    }

    private static ProcessResult Run(
        string? workingDirectory,
        Action<IDictionary<string, string?>>? configureEnvironment,
        string[] arguments,
        TimeSpan? timeLimit = null) =>
        ProcessRunner.Run(
            Executable, arguments, timeLimit ?? TimeSpan.FromMinutes(2), workingDirectory, configureEnvironment, new UTF8Encoding(false));

    /// <summary>
    /// Builds a program that must be valid. The middle end in SafeSharp takes 20 seconds on a free computer, but it took more than two
    /// minutes on a runner of GitHub that ran the unit tests at the same time.
    /// </summary>
    public static string Build(string source, string output, int optimization)
    {
        var limit = TimeSpan.FromMinutes(6);
        var result = Run(null, null, ["build", source, "-o", output, "--opt", $"{optimization}"], limit);
        Assert.False(result.TimedOut, $"the build of {source} did not finish within {limit.TotalMinutes} minutes");
        Assert.True(result.Succeeded, $"build failed ({result.ExitCode}): {result.AllOutput}");
        return output;
    }
}

internal sealed record JsonDiagnostic(string Code, string Severity, string Message, string? File, int? StartLine, int? StartColumn);

internal sealed record JsonReport(int FormatVersion, JsonDiagnostic[] Diagnostics)
{
    public static JsonReport Parse(string json) =>
        JsonSerializer.Deserialize<JsonReport>(json, JsonSerializerOptions.Web)
        ?? throw new InvalidOperationException("Empty diagnostic report.");
}

/// <summary>The official C# compiler and runtime of the pinned SDK, always in separate processes.</summary>
internal static class ManagedOracle
{
    private static readonly string Root = Metadata("DotNetRoot");
    private static readonly string RuntimeVersion = Metadata("RuntimeVersion");
    private static readonly string CompilerPath = Path.Combine(Root, "sdk", SdkVersion, "Roslyn", "bincore", "csc.dll");

    public static string DotNet { get; } = Path.Combine(Root, HostTarget.Executable("dotnet"));

    public static string SdkVersion => Metadata("SdkVersion");

    /// <summary>The reference assemblies of the pinned runtime, against which every managed program is compiled.</summary>
    public static string[] References => Directory.GetFiles(
        Path.Combine(Root, "packs", "Microsoft.NETCore.App.Ref", RuntimeVersion, "ref", "net11.0"), "*.dll");

    /// <summary>The types that .NET lacks, see ADR-0028. It stands next to the compiler.</summary>
    public static string Core { get; } = typeof(SafeSharp.None).Assembly.Location;

    /// <summary>The source files of a program: the file itself, or those of a folder (ADR-0032).</summary>
    public static string[] Sources(string source) =>
        Directory.Exists(source) ? [.. Directory.GetFiles(source, "*.cs", SearchOption.AllDirectories).Order(StringComparer.Ordinal)] : [source];

    /// <summary>Compiles with the options that define the managed half of the language contract.</summary>
    public static ProcessResult Compile(string source, string output)
    {
        string[] options =
        [
            "exec", CompilerPath, "/nologo", "/noconfig", "/nostdlib+", "/langversion:15", "/nullable:enable", "/checked-",
            "/unsafe-", "/deterministic+", "/target:exe", $"/out:{output}",
            .. References.Append(Core).Select(r => $"/reference:{r}"),
            .. Sources(source),
        ];
        var result = ProcessRunner.Run(DotNet, options, TimeSpan.FromMinutes(2));
        if (result.Succeeded)
        {
            string config = $$"""
                { "runtimeOptions": { "tfm": "net11.0", "framework": { "name": "Microsoft.NETCore.App", "version": "{{RuntimeVersion}}" },
                  "configProperties": { "System.Globalization.Invariant": true } } }
                """;
            File.WriteAllText(Path.ChangeExtension(output, ".runtimeconfig.json"), config);
            File.Copy(Core, Path.Combine(Path.GetDirectoryName(output)!, Path.GetFileName(Core)), overwrite: true);
        }

        return result;
    }

    /// <summary>Runs a program as every program runs. On Windows, only for text in ASCII.</summary>
    public static ProcessResult Execute(string assembly, string input = "") =>
        NativeProgram.RequireFinished(
            assembly, ProcessRunner.Run(DotNet, ["exec", assembly], NativeProgram.TimeLimit, outputEncoding: NativeProgram.Text, input: NativeProgram.ToBytes(input)));

    /// <summary>
    /// Runs a program in the environment of ADR-0031, with a UTF-8 console also on Windows. If it ends with an exception,
    /// the type of that exception is in the standard error. The host catches it, because Windows records unhandled exceptions
    /// in its event log.
    /// After an exception the status is -1, which Linux reports as 255, so tests compare only the output and error output.
    /// </summary>
    public static ProcessResult ExecuteInHost(string assembly, string input = "") => ExecuteInHost(assembly, NativeProgram.ToBytes(input));

    /// <inheritdoc cref="ExecuteInHost(string, string)"/>
    public static ProcessResult ExecuteInHost(string assembly, byte[] input) =>
        NativeProgram.RequireFinished(
            assembly, ProcessRunner.Run(DotNet, ["exec", Host.Value, assembly], NativeProgram.TimeLimit, outputEncoding: NativeProgram.Text, input: input));

    /// <summary>The command line of <see cref="ExecuteInHost"/>, for a test that starts the program itself.</summary>
    public static string[] CommandInHost(string assembly) => [DotNet, "exec", Host.Value, assembly];

    private static readonly Lazy<string> Host = new(() =>
    {
        var directory = new TempDirectory();
        AppDomain.CurrentDomain.ProcessExit += (_, _) => directory.Dispose();
        string source = directory.Write("host.cs", """
            using System;
            using System.Reflection;
            static class Host
            {
                static int Main(string[] arguments)
                {
                    if (OperatingSystem.IsWindows())
                    {
                        Console.InputEncoding = Console.OutputEncoding = new System.Text.UTF8Encoding(false);
                    }

                    try
                    {
                        var program = Assembly.LoadFrom(arguments[0]).EntryPoint!;
                        return program.Invoke(null, BindingFlags.DoNotWrapExceptions, null, program.GetParameters().Length == 0 ? null : [arguments[1..]], null) as int? ?? 0;
                    }
                    catch (Exception exception)
                    {
                        Console.Error.Write(exception.GetType().FullName);
                        return -1;
                    }
                }
            }
            """);
        string assembly = directory.PathOf("host.dll");
        var result = Compile(source, assembly);
        return result.Succeeded ? assembly : throw new InvalidOperationException(result.AllOutput);
    });

    private static string Metadata(string key) =>
        typeof(ManagedOracle).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().Single(a => a.Key == key).Value!;
}

/// <summary>The place in the source that the message of a failure names, see ADR-0046.</summary>
internal static partial class FailurePlace
{
    /// <summary>The message without the place, for a test of something else. A message without one stays as it is.</summary>
    public static string Remove(string error) => Place().Replace(error, "safesharp: ", 1);

    [GeneratedRegex(@"\Asafesharp: [^:\r\n]+\.cs:[1-9][0-9]*: ", RegexOptions.CultureInvariant)]
    private static partial Regex Place();
}

internal static class NativeProgram
{
    /// <summary>Detects hangs only: on a busy machine, starting a new executable alone can take many seconds.</summary>
    public static readonly TimeSpan TimeLimit = TimeSpan.FromMinutes(1);

    /// <summary>What programs write, see ADR-0031. Bytes that are not UTF-8 throw, so they cannot pass for U+FFFD.</summary>
    public static readonly Encoding Text = new UTF8Encoding(false, throwOnInvalidBytes: true);

    public static byte[] ToBytes(string input) => Text.GetBytes(input);

    /// <summary>Runs a program that must finish.</summary>
    public static ProcessResult Execute(string path, string input = "") =>
        RequireFinished(path, Run(path, [], TimeLimit, input: ToBytes(input)));

    /// <summary>Runs a program that may still be running after the given time.</summary>
    public static ProcessResult Execute(string path, TimeSpan timeout) => Run(path, [], timeout);

    /// <summary>
    /// Runs a native program. On Linux it runs through <see cref="ProgramLauncher"/>, so that one that signal N ended has
    /// the exit code -N (<see cref="HostTarget.Signaled"/>) and is never taken for one that exited with 128 + N, as .NET
    /// alone would report it: SIGABRT for the runtime's failure status 134, or SIGSEGV for an exit with 139.
    /// </summary>
    public static ProcessResult Run(
        string path,
        IEnumerable<string> arguments,
        TimeSpan timeout,
        string? workingDirectory = null,
        Action<IDictionary<string, string?>>? configureEnvironment = null,
        byte[]? input = null) =>
        HostTarget.IsWindows
            ? ProcessRunner.Run(path, arguments, timeout, workingDirectory, configureEnvironment, Text, input)
            : ProgramLauncher.Run(path, arguments, timeout, workingDirectory, configureEnvironment, input);

    public static ProcessResult RequireFinished(string path, ProcessResult result)
    {
        Assert.False(result.TimedOut, $"{Path.GetFileName(path)} did not finish within {TimeLimit.TotalSeconds:0} seconds");
        return result;
    }
}

/// <summary>One source compiled and executed three ways: .NET, native O0 and native O3.</summary>
internal sealed record DifferentialResult(string Managed, string NativeO0, string NativeO3)
{
    /// <summary>Compiles the file itself, never a re-encoded copy.</summary>
    public static DifferentialResult Run(string source, string input = "")
    {
        using var directory = new TempDirectory();
        string assembly = directory.PathOf("managed.dll");
        var compilation = ManagedOracle.Compile(source, assembly);
        string managed = compilation.Succeeded ? Describe(ManagedOracle.ExecuteInHost(assembly, input)) : $"C# compilation failed: {compilation.AllOutput}";
        return new DifferentialResult(managed, Native(directory, source, 0, input), Native(directory, source, 3, input));
    }

    private static string Native(TempDirectory directory, string source, int optimization, string input)
    {
        string executable = directory.PathOf($"native{optimization}.exe");
        var build = SafeSharpCli.RunInProcess("build", source, "-o", executable, "--opt", $"{optimization}");
        return build.Succeeded ? Describe(NativeProgram.Execute(executable, input)) : $"SafeSharp failed ({build.ExitCode}): {build.AllOutput}";
    }

    public static string Describe(ProcessResult result) =>
        Describe(result.ExitCode, result.StandardOutput) + (result.StandardError.Length == 0 ? "" : $", error '{result.StandardError}'");

    public static string Describe(int? exitCode, string output) => $"exit {exitCode}, output '{output}'";
}
