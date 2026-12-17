using System.Reflection;
using System.Runtime.Loader;
using System.Text;
using System.Text.Json;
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

    public void Dispose() => _directory.Delete(recursive: true);
}

internal static class SafeSharpCli
{
    private static readonly string Executable = Path.Combine(AppContext.BaseDirectory, "safesharp.exe");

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

    private static ProcessResult Run(
        string? workingDirectory,
        Action<IDictionary<string, string?>>? configureEnvironment,
        string[] arguments) =>
        ProcessRunner.Run(
            Executable, arguments, TimeSpan.FromMinutes(2), workingDirectory, configureEnvironment, new UTF8Encoding(false));

    public static string Build(string source, string output, int optimization)
    {
        var result = Run("build", source, "-o", output, "--opt", $"{optimization}");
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

    public static string DotNet { get; } = Path.Combine(Root, "dotnet.exe");

    public static string SdkVersion => Metadata("SdkVersion");

    /// <summary>Compiles with the options that define the managed half of the language contract.</summary>
    public static ProcessResult Compile(string source, string output)
    {
        string references = Path.Combine(Root, "packs", "Microsoft.NETCore.App.Ref", RuntimeVersion, "ref", "net10.0");
        string[] options =
        [
            "exec", CompilerPath, "/nologo", "/noconfig", "/nostdlib+", "/langversion:12", "/nullable:enable", "/checked-",
            "/unsafe-", "/deterministic+", "/target:exe", $"/out:{output}",
            .. Directory.GetFiles(references, "*.dll").Select(r => $"/reference:{r}"),
            source,
        ];
        var result = ProcessRunner.Run(DotNet, options, TimeSpan.FromMinutes(2));
        if (result.Succeeded)
        {
            string config = $$"""
                { "runtimeOptions": { "tfm": "net10.0", "framework": { "name": "Microsoft.NETCore.App", "version": "{{RuntimeVersion}}" } } }
                """;
            File.WriteAllText(Path.ChangeExtension(output, ".runtimeconfig.json"), config);
        }

        return result;
    }

    public static ProcessResult Execute(string assembly) =>
        NativeProgram.RequireFinished(assembly, ProcessRunner.Run(DotNet, ["exec", assembly], NativeProgram.TimeLimit));

    /// <summary>
    /// The type of the exception that ends the program, or null. Runs in this process, because Windows records an unhandled
    /// exception of any other process in its event log.
    /// </summary>
    public static string? ExceptionOf(string assembly)
    {
        var context = new AssemblyLoadContext(name: null, isCollectible: true);
        try
        {
            using var content = new MemoryStream(File.ReadAllBytes(assembly));
            context.LoadFromStream(content).EntryPoint!.Invoke(null, BindingFlags.DoNotWrapExceptions, null, null, null);
            return null;
        }
        catch (Exception exception)
        {
            return exception.GetType().FullName;
        }
        finally
        {
            context.Unload();
        }
    }

    private static string Metadata(string key) =>
        typeof(ManagedOracle).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().Single(a => a.Key == key).Value!;
}

internal static class NativeProgram
{
    /// <summary>Detects hangs only: on a busy machine, starting a new executable alone can take many seconds.</summary>
    public static readonly TimeSpan TimeLimit = TimeSpan.FromMinutes(1);

    /// <summary>Runs a program that must finish.</summary>
    public static ProcessResult Execute(string path) => RequireFinished(path, ProcessRunner.Run(path, [], TimeLimit));

    /// <summary>Runs a program that may still be running after the given time.</summary>
    public static ProcessResult Execute(string path, TimeSpan timeout) => ProcessRunner.Run(path, [], timeout);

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
    public static DifferentialResult Run(string source)
    {
        using var directory = new TempDirectory();
        string assembly = directory.PathOf("managed.dll");
        var compilation = ManagedOracle.Compile(source, assembly);
        string managed = compilation.Succeeded ? Describe(ManagedOracle.Execute(assembly)) : $"C# compilation failed: {compilation.AllOutput}";
        return new DifferentialResult(managed, Native(directory, source, 0), Native(directory, source, 3));
    }

    private static string Native(TempDirectory directory, string source, int optimization)
    {
        string executable = directory.PathOf($"native{optimization}.exe");
        var build = SafeSharpCli.RunInProcess("build", source, "-o", executable, "--opt", $"{optimization}");
        return build.Succeeded ? Describe(NativeProgram.Execute(executable)) : $"SafeSharp failed ({build.ExitCode}): {build.AllOutput}";
    }

    public static string Describe(ProcessResult result) => $"exit {result.ExitCode}, output '{result.AllOutput}'";
}
