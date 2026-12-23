using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.Win32;
using SafeSharp.Backend.LLVM;
using SafeSharp.Benchmarks;
using SafeSharp.Frontend.Roslyn;

[assembly: SupportedOSPlatform("windows")]

// Usage: SafeSharp.Benchmarks <report.md> [samples per round] [rounds]
// Internal: SafeSharp.Benchmarks managed-loop <assembly> <warmup calls> <samples>
if (args is ["managed-loop", var assemblyPath, var warmupText, var samplesText])
{
    return ManagedLoop(assemblyPath, int.Parse(warmupText, CultureInfo.InvariantCulture), int.Parse(samplesText, CultureInfo.InvariantCulture));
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
Process.GetCurrentProcess().ProcessorAffinity = 0x3C;
Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.AboveNormal;

string programs = Path.Combine(AppContext.BaseDirectory, "programs");
var directory = Directory.CreateTempSubdirectory("safesharp-benchmark-");
var toolchain = NativeToolchain.Locate();
var backend = new NativeBackend(toolchain);
string self = Environment.ProcessPath!;
string dotnet = Path.Combine(RuntimeEnvironment.GetRuntimeDirectory(), "../../../dotnet.exe");
var report = new StringBuilder();
try
{
    Describe();
    foreach (string name in new[] { "Arithmetic", "Allocations", "Primes", "Entities" })
    {
        Compare(name);
    }

    CompareProcesses();
    File.WriteAllText(args[0], report.ToString());
    return 0;
}
finally
{
    directory.Delete(recursive: true);
}

void Describe()
{
    using var processor = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0");
    string rustc = ProcessRunner.Run("rustc", ["--version", "--verbose"], TimeSpan.FromMinutes(1)).StandardOutput;
    report.Append(CultureInfo.InvariantCulture, $"""
        - Processor: {processor?.GetValue("ProcessorNameString")?.ToString()?.Trim('\0', ' ')}, {RuntimeInformation.OSDescription}; all processes on logical processors 2 to 5, priority above normal
        - .NET: {RuntimeInformation.FrameworkDescription}, Release, default settings (tiered compilation with PGO, concurrent workstation GC), {ManagedWarmup} warmup calls
        - SafeSharp: LLVM {NativeToolchain.RequiredLlvmVersion}, `--opt 3`, {NativeWarmup} warmup calls
        - Rust: {rustc.Split('\n')[0].Trim()} ({rustc.Split('\n').Single(l => l.StartsWith("LLVM", StringComparison.Ordinal)).Trim()}), `-C opt-level=3`, {NativeWarmup} warmup calls
        - {samples * rounds} calls per program and implementation: {rounds} rounds of {samples} calls, a new process per round, implementations alternating


        """);
}

void Compare(string name)
{
    var loops = new List<(string Name, Func<bool, MeasuredRun> Run)>
    {
        ("SafeSharp", counts => MeasuredProcess.Run(NativeLoop(name, counts))),
        ("Rust", counts => MeasuredProcess.Run(RustLoop(name, counts))),
        (".NET, same source", _ => MeasuredProcess.Run(self, "managed-loop", Managed(name), $"{ManagedWarmup}", $"{samples}")),
    };
    if (File.Exists(Path.Combine(programs, $"{name}.Idiomatic.cs")))
    {
        loops.Add((".NET, idiomatic", _ => MeasuredProcess.Run(self, "managed-loop", Managed($"{name}.Idiomatic"), $"{ManagedWarmup}", $"{samples}")));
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

        Milliseconds from creating the process to its end, {samples} runs each after one that is not counted, and the largest peak working set. The .NET sizes exclude the shared runtime.

        | Program | Implementation | p50 | p95 | p99 | Peak working set | File size |
        | --- | --- | ---: | ---: | ---: | ---: | ---: |

        """);
    foreach (string name in new[] { "Startup", "Allocations", "Primes", "Entities" })
    {
        string native = directory.FullName + $"/{name}.exe";
        backend.Build(Emit(name), SafeSharp.Backend.LLVM.OptimizationLevel.O3, native);
        string rust = Rust($"{name}-rust", NativeHarness.RustProgram(Source($"{name}.rs")));
        string managed = Managed(name);
        Report("SafeSharp", native, native, []);
        Report("Rust", rust, rust, []);
        Report(".NET", managed, dotnet, ["exec", managed]);

        void Report(string implementation, string file, string executable, string[] arguments)
        {
            MeasuredProcess.Run(executable, arguments);
            MeasuredRun[] runs = [.. Enumerable.Range(0, samples).Select(_ => MeasuredProcess.Run(executable, arguments))];
            double[] elapsed = [.. runs.Select(r => r.Elapsed).Order()];
            report.Append(
                CultureInfo.InvariantCulture,
                $"| {name} | {implementation} | {Format(Percentile(elapsed, 50))} | {Format(Percentile(elapsed, 95))} | {Format(Percentile(elapsed, 99))} | {runs.Max(r => r.PeakWorkingSet) / 1024:N0} KB | {new FileInfo(file).Length / 1024.0:N1} KB |\n");
        }
    }
}

string Source(string file) => File.ReadAllText(Path.Combine(programs, file));

string Emit(string name)
{
    var result = RoslynFrontend.Compile($"{name}.cs", File.ReadAllBytes(Path.Combine(programs, $"{name}.cs")));
    return LlvmEmitter.Emit(result.Program ?? throw new InvalidOperationException(string.Join('\n', result.Diagnostics)), $"{name}.cs", toolchain.Target);
}

string NativeLoop(string name, bool counts) => Once($"{name}-native{(counts ? "-counts" : "")}.exe", path =>
{
    string module = NativeHarness.LlvmLoop(Emit(name), NativeWarmup, samples);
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
    var result = ProcessRunner.Run("rustc", ["--edition", "2024", "-C", "opt-level=3", "--cap-lints", "allow", "-o", path, file], TimeSpan.FromMinutes(2));
    Require(result.Succeeded, result.AllOutput);
});

string Managed(string name) => Once($"{name}.dll", path =>
{
    string[] references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator);
    var compilation = CSharpCompilation.Create(
        name.Replace('.', '_'),
        [CSharpSyntaxTree.ParseText(Source($"{name}.cs"), new CSharpParseOptions(RoslynFrontend.SourceLanguageVersion))],
        references.Where(r => Path.GetFileName(r).StartsWith("System.", StringComparison.Ordinal)).Select(r => MetadataReference.CreateFromFile(r)),
        new CSharpCompilationOptions(OutputKind.ConsoleApplication, optimizationLevel: Microsoft.CodeAnalysis.OptimizationLevel.Release));
    var result = compilation.Emit(path);
    Require(result.Success, string.Join('\n', result.Diagnostics));
    File.WriteAllText(Path.ChangeExtension(path, ".runtimeconfig.json"), $$"""
        { "runtimeOptions": { "tfm": "net11.0", "framework": { "name": "Microsoft.NETCore.App", "version": "{{Environment.Version}}" } } }
        """);
});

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
