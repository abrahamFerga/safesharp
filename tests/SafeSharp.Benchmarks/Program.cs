using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.Win32;
using SafeSharp.Backend.LLVM;
using SafeSharp.Benchmarks;
using SafeSharp.Frontend.Roslyn;

// Usage: SafeSharp.Benchmarks <report.md> [samples per round] [rounds]
//    or: SafeSharp.Benchmarks api <report.md> [seconds] [numbers of connections, as 1,16]
//    or: SafeSharp.Benchmarks api-long <report.md> [minutes]
// Internal: SafeSharp.Benchmarks managed-loop <assembly> <warmup calls> <samples>
if (args is ["managed-loop", var assemblyPath, var warmupText, var samplesText])
{
    return ManagedLoop(assemblyPath, int.Parse(warmupText, CultureInfo.InvariantCulture), int.Parse(samplesText, CultureInfo.InvariantCulture));
}

if (args is ["api-load", ..])
{
    return ApiLoad.Send(args[1..]);
}

string? apiReport = args is ["api" or "api-long", var apiPath, ..] ? apiPath : null;
bool isLong = args is ["api-long", ..];
double apiSeconds = apiReport != null && args.Length > 2 ? double.Parse(args[2], CultureInfo.InvariantCulture) : 10; // Minutes for a long run.
int[] apiConnections = apiReport != null && args.Length > 3 ? [.. args[3].Split(',').Select(c => int.Parse(c, CultureInfo.InvariantCulture))] : [1];
if (apiReport != null)
{
    args = [apiReport];
}

if (args.Length is 0 or > 3)
{
    Console.Error.WriteLine("usage: SafeSharp.Benchmarks <report.md> [samples per round] [rounds]");
    return 2;
}

int samples = args.Length > 1 ? int.Parse(args[1], CultureInfo.InvariantCulture) : 100;
int rounds = args.Length > 2 ? int.Parse(args[2], CultureInfo.InvariantCulture) : 5;
const int NativeWarmup = 10;

// Calls are compiled again after 30 calls and then in the background, so both a number of calls and time must pass.
const int ManagedWarmup = 200;

// One set of cores for every process, because cores can differ. Children inherit it.
if (Environment.ProcessorCount < 4)
{
    Console.Error.WriteLine("the benchmarks need 4 logical processors");
    return 2;
}

int firstProcessor = Environment.ProcessorCount >= 6 ? 2 : 1;
int lastProcessor = Environment.ProcessorCount >= 6 ? 5 : 3;
string priority = "above normal";
if (apiReport == null && (OperatingSystem.IsWindows() || OperatingSystem.IsLinux()))
{
    Process.GetCurrentProcess().ProcessorAffinity = (1 << (lastProcessor + 1)) - (1 << firstProcessor);
}

try
{
    Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.AboveNormal;
}
catch (System.ComponentModel.Win32Exception)
{
    // Linux lets only root do this.
    priority = "normal";
}

string programs = Path.Combine(AppContext.BaseDirectory, "programs");
var directory = Directory.CreateTempSubdirectory("safesharp-benchmark-");
var toolchain = NativeToolchain.Locate();
var backend = new NativeBackend(toolchain);
string self = Path.Combine(AppContext.BaseDirectory, "SafeSharp.Benchmarks.dll");
string dotnet = Path.Combine(RuntimeEnvironment.GetRuntimeDirectory(), "../../..", OperatingSystem.IsWindows() ? "dotnet.exe" : "dotnet");
string aotProject = FindAotProject();
var report = new StringBuilder();
try
{
    if (apiReport != null)
    {
        CompareApi();
        File.WriteAllText(apiReport, report.ToString());
        return 0;
    }

    Describe();
    foreach (string name in new[] { "Arithmetic", "Allocations", "Primes", "Entities", "Collections", "TextJoins", "TextCopies", "TextBuilder" })
    {
        Compare(name);
    }

    CompareProcesses();
    CompareJson();
    CompareFiles();
    CompareThreads();
    File.WriteAllText(args[0], report.ToString());
    return 0;
}
finally
{
    directory.Delete(recursive: true);
    MeasuredProcess.DeleteFiles();
}

void Describe()
{
    string rustc = ProcessRunner.Run("rustc", ["--version", "--verbose"], TimeSpan.FromMinutes(1)).StandardOutput;
    report.Append(CultureInfo.InvariantCulture, $"""
        - Processor: {ProcessorName()}, {Environment.ProcessorCount} logical processors, {RuntimeInformation.OSDescription}; all processes on logical processors {firstProcessor} to {lastProcessor}, priority {priority}
        - .NET: {RuntimeInformation.FrameworkDescription}, Release, default settings (tiered compilation with PGO, concurrent workstation GC), {ManagedWarmup} warmup calls
        - Native AOT: the compiler package of `tools/native-aot`, Release, default settings (optimized for a balance of speed and size, concurrent workstation GC), {NativeWarmup} warmup calls
        - SafeSharp: LLVM {NativeToolchain.RequiredLlvmVersion}, `--opt 3`, {NativeWarmup} warmup calls
        - Rust: {rustc.Split('\n')[0].Trim()} ({rustc.Split('\n').Single(l => l.StartsWith("LLVM", StringComparison.Ordinal)).Trim()}), `-C opt-level=3 -C strip=symbols`, {NativeWarmup} warmup calls
        - {samples * rounds} calls per program and implementation: {rounds} rounds of {samples} calls, a new process per round, implementations alternating


        """);
}

static string ProcessorName()
{
    if (OperatingSystem.IsWindows())
    {
        using var processor = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0");
        return processor?.GetValue("ProcessorNameString")?.ToString()?.Trim('\0', ' ') ?? "unknown";
    }

    return File.ReadLines("/proc/cpuinfo").FirstOrDefault(l => l.StartsWith("model name", StringComparison.Ordinal))?.Split(": ")[^1] ?? "unknown";
}

void Compare(string name)
{
    var loops = new List<(string Name, Func<bool, MeasuredRun> Run)>
    {
        ("SafeSharp", counts => MeasuredProcess.Run(NativeLoop(name, counts))),
        ("Rust", counts => MeasuredProcess.Run(RustLoop(name, counts))),
        (".NET, same source", _ => MeasuredProcess.Run(dotnet, "exec", self, "managed-loop", Managed(name), $"{ManagedWarmup}", $"{samples}")),
        (".NET, Native AOT", _ => MeasuredProcess.Run(AotLoop(name))),
    };
    if (File.Exists(Path.Combine(programs, $"{name}.Idiomatic.cs")))
    {
        loops.Add((".NET, idiomatic", _ => MeasuredProcess.Run(dotnet, "exec", self, "managed-loop", Managed($"{name}.Idiomatic"), $"{ManagedWarmup}", $"{samples}")));
        loops.Add((".NET, Native AOT, idiomatic", _ => MeasuredProcess.Run(AotLoop($"{name}.Idiomatic"))));
    }

    var times = loops.Select(_ => new List<double[]>()).ToArray();
    var collections = new long[loops.Count];
    for (int round = 0; round < rounds; round++)
    {
        for (int i = 0; i < loops.Count; i++)
        {
            var (allocated, roundTimes) = Parse(loops[i].Run(false).Output);
            collections[i] = allocated;
            times[i].Add(roundTimes);
        }
    }

    report.Append(CultureInfo.InvariantCulture, $"### {name}\n\nMilliseconds per call.\n\n");
    report.Append("| Implementation | p50 | p95 | p99 | Minimum | Maximum | p50 of each round | Allocations per call |\n| --- | ---: | ---: | ---: | ---: | ---: | --- | ---: |\n");
    for (int i = 0; i < loops.Count; i++)
    {
        double[] all = [.. times[i].SelectMany(t => t).Order()];
        string medians = string.Join(", ", times[i].Select(t => Format(Percentile([.. t.Order()], 50))));
        bool isNative = !loops[i].Name.StartsWith('.');
        string allocations = isNative
            ? $"{Parse(loops[i].Run(true).Output).Header / (samples + NativeWarmup)}"
            : $"{collections[i] / samples:N0} bytes";
        report.Append(
            CultureInfo.InvariantCulture,
            $"| {loops[i].Name} | {Format(Percentile(all, 50))} | {Format(Percentile(all, 95))} | {Format(Percentile(all, 99))} | {Format(all[0])} | {Format(all[^1])} | {medians} | {allocations} |\n");
        Console.WriteLine($"{name}, {loops[i].Name}: p50 {Format(Percentile(all, 50))} ms");
    }

    report.Append('\n');
}

void CompareProcesses()
{
    report.Append(CultureInfo.InvariantCulture, $"""
        ### Whole processes

        Milliseconds from creating the process to its end, {samples} runs each after one that is not counted, implementations alternating, and the largest peak working set. The .NET sizes exclude the shared runtime.

        | Program | Implementation | p50 | p95 | p99 | Peak working set | File size |
        | --- | --- | ---: | ---: | ---: | ---: | ---: |

        """);
    foreach (string name in new[] { "Startup", "Allocations", "Primes", "Entities", "Collections" })
    {
        MeasureProcesses(name, name, null, MeasuredProcess.ExpectedExitCode, samples);
    }

    report.Append('\n');
}

// The tool of examples/v01 on files that it writes the same way again, with what the four sides wrote compared.
void CompareJson()
{
    report.Append(CultureInfo.InvariantCulture, $"""
        ### The JSON tool of `examples/v01`

        Whole processes that read JSON from the standard input, build a tree and write it formatted. {Math.Max(1, samples / 5)} runs each after one that is not counted. Every output is compared.

        | Input | Implementation | p50 | p95 | p99 | Peak working set | File size |
        | --- | --- | ---: | ---: | ---: | ---: | ---: |

        """);
    foreach (int records in new[] { 10, 50_000 })
    {
        string input = Path.Combine(directory.FullName, $"{records}.json");
        File.WriteAllText(input, Json(records));
        MeasureProcesses("Json", $"{records:N0} records, {new FileInfo(input).Length / 1024.0:N0} KB", input, 0, Math.Max(1, samples / 5));
    }
}

// The files stay in the memory of the system: nothing waits for the disk, and all sides have the same folder.
void CompareFiles()
{
    report.Append(CultureInfo.InvariantCulture, $"""

        ### Files

        Whole processes that write files in parts of at most 64 KB, and read them again. The system keeps the files in memory. {Math.Max(1, samples / 5)} runs each after one that is not counted.

        | Files | Implementation | p50 | p95 | p99 | Peak working set | File size |
        | --- | --- | ---: | ---: | ---: | ---: | ---: |

        """);
    string folder = directory.CreateSubdirectory("files").FullName + Path.DirectorySeparatorChar;
    foreach (var (kind, label) in new[] { ("large", "one of 512 MB"), ("small", "5,000 of 4,000 bytes") })
    {
        string input = Path.Combine(directory.FullName, $"{kind}.input");
        File.WriteAllText(input, $"{kind}\n{folder}\n");
        MeasureProcesses("Files", label, input, MeasuredProcess.ExpectedExitCode, Math.Max(1, samples / 5));
    }
}

void CompareThreads()
{
    report.Append(CultureInfo.InvariantCulture, $"""

        ### Threads

        Whole processes on {lastProcessor - firstProcessor + 1} logical processors. The amount of work does not depend on the number of threads. {Math.Max(1, samples / 5)} runs each after one that is not counted.

        | Work, threads | Implementation | p50 | p95 | p99 | Peak working set | File size |
        | --- | --- | ---: | ---: | ---: | ---: | ---: |

        """);
    foreach (var (kind, label) in new[]
    {
        ("sum", "a sum in parts"), ("allocate", "20,000,000 objects and arrays"), ("lock", "8,000,000 times one lock"),
        ("queue", "2,000,000 objects through a queue"), ("turns", "200,000 handovers"),
    })
    {
        foreach (int threads in new[] { 1, 2, 4, 8, 16 })
        {
            string input = Path.Combine(directory.FullName, $"{kind}{threads}.input");
            File.WriteAllText(input, $"{kind}\n{threads}\n");
            MeasureProcesses("Threads", $"{label}, {threads}", input, MeasuredProcess.ExpectedExitCode, Math.Max(1, samples / 5));
        }
    }
}

static string Json(int records)
{
    var random = new Random(2026);
    var text = new StringBuilder("[");
    for (int i = 0; i < records; i++)
    {
        string end = i + 1 < records ? "," : "";
        text.Append(
            CultureInfo.InvariantCulture,
            $"{{\"id\":{i},\"name\":\"Person {random.Next(100_000)}\",\"active\":{(random.Next(2) == 0 ? "true" : "false")},\"score\":{random.Next(10_000)}.{random.Next(10, 99)},\"tags\":[\"a{random.Next(9)}\",\"\\u00e9t\u00e9\",null],\"address\":{{\"street\":\"Road {random.Next(500)}\",\"points\":[{random.Next(90)},{random.Next(90)}]}}}}{end}\n");
    }

    return text.Append("]\n").ToString();
}

void MeasureProcesses(string name, string label, string? input, int exitCode, int count)
{
    string native = Once($"{name}.exe", path => backend.Build(Emit(name), SafeSharp.Backend.LLVM.OptimizationLevel.O3, path));
    string rust = Rust($"{name}-rust", NativeHarness.RustProgram(Source($"{name}.rs")));
    string managed = Managed(name);
    string aot = Aot(name, [.. Sources(name).Select(File.ReadAllText)]);
    (string Name, string File, string Executable, string[] Arguments)[] sides =
    [
        ("SafeSharp", native, native, []),
        ("Rust", rust, rust, []),
        (".NET", managed, dotnet, ["exec", managed]),
        (".NET, Native AOT", aot, aot, []),
    ];
    string? output = null;
    var runs = sides.Select(_ => new List<MeasuredRun>()).ToArray();
    for (int run = 0; run <= count; run++)
    {
        for (int i = 0; i < sides.Length; i++)
        {
            var measured = MeasuredProcess.Run(sides[i].Executable, sides[i].Arguments, input, exitCode);
            Require((output ??= measured.Output) == measured.Output, $"{sides[i].Name} wrote something else for {label}");
            if (run > 0)
            {
                runs[i].Add(measured);
            }
        }
    }

    for (int i = 0; i < sides.Length; i++)
    {
        double[] elapsed = [.. runs[i].Select(r => r.Elapsed).Order()];
        report.Append(
            CultureInfo.InvariantCulture,
            $"| {label} | {sides[i].Name} | {Format(Percentile(elapsed, 50))} | {Format(Percentile(elapsed, 95))} | {Format(Percentile(elapsed, 99))} | {runs[i].Max(r => r.PeakWorkingSet) / 1024:N0} KB | {new FileInfo(sides[i].File).Length / 1024.0:N1} KB |\n");
        Console.WriteLine($"{label}, {sides[i].Name}: p50 {Format(Percentile(elapsed, 50))} ms");
    }
}

void CompareApi()
{
    string native = Once("Api.exe", path => backend.Build(Emit("Api"), SafeSharp.Backend.LLVM.OptimizationLevel.O3, path));
    File.Copy(Path.Combine(programs, "Json.rs"), Path.Combine(directory.FullName, "Json.rs"));
    string rust = Rust("Api-rust", Source("Api.rs"));
    string managed = Managed("Api");
    string aspNet = Managed("ApiAspNet");
    if (isLong)
    {
        ApiBenchmark.RunLong(report, directory, dotnet, [new("SafeSharp", native, []), new("Rust, standard library", rust, []), new(".NET, same source, workstation GC", dotnet, ["exec", managed])], apiSeconds);
        return;
    }

    string aot = Aot("Api", [.. Sources("Api").Select(File.ReadAllText)]);
    ApiBenchmark.Run(
        report,
        directory,
        dotnet,
        [
            new("SafeSharp", native, []),
            new("Rust, standard library", rust, []),
            new(".NET, same source, workstation GC", dotnet, ["exec", managed]),
            new(".NET, same source, server GC", dotnet, ["exec", managed], ("DOTNET_gcServer", "1")),
            new(".NET, Native AOT, same source", aot, []),
            new("ASP.NET Core, workstation GC", dotnet, ["exec", aspNet], ("DOTNET_gcServer", "0")),
            new("ASP.NET Core, server GC", dotnet, ["exec", aspNet], ("DOTNET_gcServer", "1")),
        ],
        apiConnections,
        apiSeconds);
}

// The two examples are folders, every other program one file.
string[] Sources(string name) => name switch
{
    "Json" => [.. Directory.GetFiles(Path.Combine(programs, "JsonFormat"), "*.cs").Order(StringComparer.Ordinal)],
    "Api" => [.. Directory.GetFiles(Path.Combine(programs, "Api"), "*.cs").Order(StringComparer.Ordinal), .. Sources("Json").Where(f => Path.GetFileName(f) is not ("Input.cs" or "Program.cs"))],
    _ => [Path.Combine(programs, $"{name}.cs")],
};

string Source(string file) => File.ReadAllText(Path.Combine(programs, file));

string Emit(string name)
{
    var result = RoslynFrontend.Compile([.. Sources(name).Select(f => new SourceFile(Path.GetFileName(f), File.ReadAllBytes(f)))]);
    return LlvmEmitter.Emit(result.Program ?? throw new InvalidOperationException(string.Join('\n', result.Diagnostics)), $"{name}.cs", toolchain.Target);
}

string NativeLoop(string name, bool counts) => Once($"{name}-native{(counts ? "-counts" : "")}.exe", path =>
{
    string module = NativeHarness.LlvmLoop(Emit(name), toolchain.Target, NativeWarmup, samples);
    if (!counts)
    {
        backend.Build(module, SafeSharp.Backend.LLVM.OptimizationLevel.O3, path);
        return;
    }

    // The same optimization as in the measured program, and no other after it.
    string file = Path.ChangeExtension(path, ".ll");
    File.WriteAllText(file, module);
    var result = ProcessRunner.Run(toolchain.Opt, ["-passes=default<O3>", "-S", file], TimeSpan.FromMinutes(2));
    Require(result.Succeeded, result.AllOutput);
    backend.Build(NativeHarness.CountAllocations(result.StandardOutput), SafeSharp.Backend.LLVM.OptimizationLevel.O0, path);
});

string RustLoop(string name, bool counts) =>
    Rust($"{name}-rust-loop{(counts ? "-counts" : "")}", NativeHarness.RustLoop(Source($"{name}.rs"), NativeWarmup, samples, counts));

string Rust(string name, string source) => Once($"{name}.exe", path =>
{
    string file = Path.ChangeExtension(path, ".rs");
    File.WriteAllText(file, source);
    var result = ProcessRunner.Run("rustc", ["--edition", "2024", "-C", "opt-level=3", "-C", "strip=symbols", "--cap-lints", "allow", "-o", path, file], TimeSpan.FromMinutes(2));
    Require(result.Succeeded, result.AllOutput);
});

string Managed(string name) => Once($"{name}.dll", path =>
{
    bool usesAspNet = name == "ApiAspNet";
    string framework = usesAspNet ? "Microsoft.AspNetCore.App" : "Microsoft.NETCore.App";
    string[] references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator);
    var compilation = CSharpCompilation.Create(
        name.Replace('.', '_'),
        Sources(name).Select(f => CSharpSyntaxTree.ParseText(File.ReadAllText(f), new CSharpParseOptions(RoslynFrontend.SourceLanguageVersion))),
        references.Where(r => Path.GetDirectoryName(r) + Path.DirectorySeparatorChar == RuntimeEnvironment.GetRuntimeDirectory()).Append(typeof(SafeSharp.None).Assembly.Location).Concat(usesAspNet ? AspNetReferences() : []).Select(r => MetadataReference.CreateFromFile(r)),
        new CSharpCompilationOptions(OutputKind.ConsoleApplication, optimizationLevel: Microsoft.CodeAnalysis.OptimizationLevel.Release, nullableContextOptions: NullableContextOptions.Enable));
    string core = typeof(SafeSharp.None).Assembly.Location;
    File.Copy(core, Path.Combine(directory.FullName, Path.GetFileName(core)), overwrite: true);
    var result = compilation.Emit(path);
    Require(result.Success, string.Join('\n', result.Diagnostics));
    File.WriteAllText(Path.ChangeExtension(path, ".runtimeconfig.json"), $$"""
        { "runtimeOptions": { "tfm": "net11.0", "framework": { "name": "{{framework}}", "version": "{{Environment.Version}}" },
          "configProperties": { "System.Globalization.Invariant": true } } }
        """);
});

// The shared framework of the same version.
static string[] AspNetReferences() => Directory.GetFiles(
    Path.Combine(RuntimeEnvironment.GetRuntimeDirectory(), "../../Microsoft.AspNetCore.App", $"{Environment.Version}"), "Microsoft.*.dll");

string AotLoop(string name) => Aot($"{name}-loop", [NativeHarness.WithVisibleMain(Source($"{name}.cs")), NativeHarness.AotLoop(NativeWarmup, samples)], "Harness");

string Aot(string name, string[] sources, string startup = "")
{
    string output = Path.Combine(directory.FullName, $"{name}-aot");
    string program = Path.Combine(output, "out", OperatingSystem.IsWindows() ? "program.exe" : "program");
    if (!Directory.Exists(output))
    {
        string folder = Directory.CreateDirectory(Path.Combine(output, "sources")).FullName;
        for (int i = 0; i < sources.Length; i++)
        {
            File.WriteAllText(Path.Combine(folder, $"{i}.cs"), sources[i]);
        }

        var result = ProcessRunner.Run(
            dotnet,
            [
                "publish", aotProject, "--no-restore", "-c", "Release", "-r", OperatingSystem.IsWindows() ? "win-x64" : "linux-x64", "-nodeReuse:false", "--tl:off",
                $"-p:SafeSharpSource={folder}", $"-p:SafeSharpCore={typeof(SafeSharp.None).Assembly.Location}", "-p:SafeSharpUtf8Console=false", $"-p:StartupObject={startup}",
                $"-p:IntermediateOutputPath={output}/obj/", $"-p:OutputPath={output}/bin/", "-o", Path.Combine(output, "out"),
            ],
            TimeSpan.FromMinutes(5));
        Require(result.Succeeded, result.AllOutput);
    }

    return program;
}

string FindAotProject()
{
    var folder = new DirectoryInfo(AppContext.BaseDirectory);
    while (!File.Exists(Path.Combine(folder.FullName, "SafeSharp.slnx")))
    {
        folder = folder.Parent ?? throw new InvalidOperationException("The benchmarks are not in the repository.");
    }

    string project = Path.Combine(folder.FullName, "tools", "native-aot", "native-aot.csproj");
    var restore = ProcessRunner.Run(dotnet, ["restore", project, "--locked-mode"], TimeSpan.FromMinutes(10));
    Require(restore.Succeeded, restore.AllOutput);
    return project;
}

string Once(string file, Action<string> create)
{
    string path = Path.Combine(directory.FullName, file);
    if (!File.Exists(path))
    {
        create(path);
    }

    return path;
}

static void Require(bool condition, string message)
{
    if (!condition)
    {
        throw new InvalidOperationException(message);
    }
}

// The first line is the timer frequency, the second the number of allocations, or of allocated bytes on .NET.
static (long Header, double[] Times) Parse(string output)
{
    long[] lines = [.. output.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(l => long.Parse(l, CultureInfo.InvariantCulture))];
    return (lines[1], [.. lines.Skip(2).Select(ticks => ticks * 1_000.0 / lines[0])]);
}

// The smallest sample that at least the given share of all samples does not exceed.
static double Percentile(double[] sorted, int percent) => sorted[(int)Math.Ceiling(sorted.Length * percent / 100.0) - 1];

static string Format(double milliseconds) => milliseconds.ToString("0.00", CultureInfo.InvariantCulture);

static int ManagedLoop(string assembly, int warmup, int samples)
{
    var program = Assembly.LoadFrom(assembly).EntryPoint!.CreateDelegate<Func<int>>();
    for (int i = 0; i < warmup; i++)
    {
        Require(program() == MeasuredProcess.ExpectedExitCode, "wrong result");
    }

    // Lets the background compilation finish.
    Thread.Sleep(500);
    for (int i = 0; i < warmup / 4; i++)
    {
        program();
    }

    long[] times = new long[samples];
    long before = GC.GetAllocatedBytesForCurrentThread();
    for (int i = 0; i < samples; i++)
    {
        long start = Stopwatch.GetTimestamp();
        int result = program();
        times[i] = Stopwatch.GetTimestamp() - start;
        Require(result == MeasuredProcess.ExpectedExitCode, "wrong result");
    }

    long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
    Console.Write($"{Stopwatch.Frequency}\n{allocated}\n{string.Concat(times.Select(t => $"{t}\n"))}");
    return MeasuredProcess.ExpectedExitCode;
}
