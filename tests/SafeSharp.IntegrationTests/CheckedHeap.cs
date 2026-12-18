using System.Globalization;
using SafeSharp.Backend.LLVM;

namespace SafeSharp.IntegrationTests;

/// <param name="Allocated">Number of objects allocated, or null if the program did not reach its end.</param>
/// <param name="Process">Its standard output is only what the program itself wrote.</param>
internal sealed record CheckedRun(ProcessResult Process, long? Allocated, long? Freed);

/// <summary>
/// Runs a module produced by the compiler with a diagnostic allocator in place of the C runtime heap. Every object gets
/// its own pages, ends at the last committed byte, and its pages are decommitted when it is freed. An access after the
/// free, a second free or an access past the end therefore crashes the process. Like free of C, the function ignores null;
/// a missing free is still noticed, by the counters. Address space is never reused. Fresh
/// pages are always zero, so missing zero initialization must be tested on the normal heap. At exit
/// the program prints how many objects were allocated and freed.
/// <para>
/// All pages are in one region that is reserved at the start. With a region for each object, Windows needed hours to
/// clean up after a program with a million of them, and nothing could interrupt that. There is also a limit for the number
/// of objects.
/// </para>
/// </summary>
internal static class CheckedHeap
{
    /// <summary>Separates the output of the program from the counters. SafeSharp programs under test do not write it.</summary>
    private const char Marker = '\x01';

    private const long RegionSize = 1L << 40;
    private const int MaxObjects = 200_000;
    private const int TooManyObjects = 99;

    private static readonly string Runtime = $$"""

        declare ptr @VirtualAlloc(ptr, i64, i32, i32)
        declare i32 @VirtualFree(ptr, i64, i32)
        declare i32 @SetErrorMode(i32)
        declare void @ExitProcess(i32)
        declare ptr @_ui64toa(i64, ptr, i32)
        declare i64 @strlen(ptr)

        @checked_allocated = internal global i64 0
        @checked_freed = internal global i64 0
        @checked_place = internal global ptr null
        @checked_marker = internal constant [1 x i8] c"\01"
        @checked_separator = internal constant [1 x i8] c"/"

        define internal ptr @checked_calloc(i64 %count, i64 %size) {
          %n = load i64, ptr @checked_allocated
          %excessive = icmp uge i64 %n, {{MaxObjects}}
          br i1 %excessive, label %end, label %allocate
        end:
          call void @ExitProcess(i32 {{TooManyObjects}})
          br label %allocate
        allocate:
          %bytes = mul i64 %count, %size
          %with_header = add i64 %bytes, 4111
          %committed = and i64 %with_header, -4096
          %occupied = add i64 %committed, 4096
          %base = load ptr, ptr @checked_place
          %next_place = getelementptr i8, ptr %base, i64 %occupied
          store ptr %next_place, ptr @checked_place
          %first = call ptr @VirtualAlloc(ptr %base, i64 %committed, i32 4096, i32 4)
          %offset = sub i64 %committed, %bytes
          %object = getelementptr i8, ptr %first, i64 %offset
          %base_slot = getelementptr i8, ptr %object, i64 -16
          store volatile ptr %base, ptr %base_slot, align 1
          %size_slot = getelementptr i8, ptr %object, i64 -8
          store volatile i64 %committed, ptr %size_slot, align 1
          %next = add i64 %n, 1
          store i64 %next, ptr @checked_allocated
          ret ptr %object
        }

        define internal void @checked_free(ptr %object) {
          %missing = icmp eq ptr %object, null
          br i1 %missing, label %done, label %free
        free:
          %base_slot = getelementptr i8, ptr %object, i64 -16
          %base = load volatile ptr, ptr %base_slot, align 1
          %size_slot = getelementptr i8, ptr %object, i64 -8
          %committed = load volatile i64, ptr %size_slot, align 1
          %ignored = call i32 @VirtualFree(ptr %base, i64 %committed, i32 16384)
          %n = load i64, ptr @checked_freed
          %next = add i64 %n, 1
          store i64 %next, ptr @checked_freed
          br label %done
        done:
          ret void
        }

        define internal void @checked_print(i64 %value) {
          %buffer = alloca [32 x i8]
          %text = call ptr @_ui64toa(i64 %value, ptr %buffer, i32 10)
          %length = call i64 @strlen(ptr %text)
          %length32 = trunc i64 %length to i32
          %ignored = call i32 @_write(i32 1, ptr %text, i32 %length32)
          ret void
        }

        define i32 @main() {
          %mode = call i32 @SetErrorMode(i32 3)
          %region = call ptr @VirtualAlloc(ptr null, i64 {{RegionSize}}, i32 8192, i32 1)
          store ptr %region, ptr @checked_place
          %status = call i32 @checked_program()
          %marked = call i32 @_write(i32 1, ptr @checked_marker, i32 1)
          %allocated = load i64, ptr @checked_allocated
          call void @checked_print(i64 %allocated)
          %ignored = call i32 @_write(i32 1, ptr @checked_separator, i32 1)
          %freed = load i64, ptr @checked_freed
          call void @checked_print(i64 %freed)
          ret i32 %status
        }
        """;

    private static readonly Lazy<NativeToolchain> Toolchain = new(NativeToolchain.Locate);

    public static CheckedRun Run(string source, OptimizationLevel level, string input = "") => RunModule(EmitModule(source), level, input);

    /// <summary>The module exactly as the command line writes it.</summary>
    public static string EmitModule(string source)
    {
        using var directory = new TempDirectory();
        string module = directory.PathOf("program.ll");
        var result = SafeSharpCli.RunInProcess("emit-llvm", source, "-o", module);
        Assert.True(result.Succeeded, result.AllOutput);
        return File.ReadAllText(module);
    }

    public static CheckedRun RunModule(string module, OptimizationLevel level, string input = "")
    {
        // The functions are renamed so that LLVM does not apply what it knows about the real ones.
        string instrumented = module;
        Replace("define i32 @main()", "define internal i32 @checked_program()");
        instrumented = instrumented
            .Replace("declare ptr @calloc(i64, i64)\n", "", StringComparison.Ordinal)
            .Replace("declare void @free(ptr)\n", "", StringComparison.Ordinal)
            .Replace("@calloc(", "@checked_calloc(", StringComparison.Ordinal)
            .Replace("@free(", "@checked_free(", StringComparison.Ordinal);

        // A program without a heap and without output does not need this function itself.
        const string Write = "declare i32 @_write(i32, ptr, i32)\n";
        string write = instrumented.Contains(Write, StringComparison.Ordinal) ? "" : Write;
        var process = Execute(instrumented + Runtime + write, level, input);
        Assert.False(
            process.ExitCode == TooManyObjects && !process.StandardOutput.Contains(Marker, StringComparison.Ordinal),
            $"the program creates more than {MaxObjects} objects, which is too much for the checked heap");
        if (process.StandardOutput.Split(Marker) is not [var output, var counters])
        {
            return new CheckedRun(process, null, null);
        }

        long[] counts = [.. counters.Split('/').Select(c => long.Parse(c, CultureInfo.InvariantCulture))];
        return new CheckedRun(process with { StandardOutput = output }, counts[0], counts[1]);

        void Replace(string oldText, string newText)
        {
            Assert.Equal(2, instrumented.Split(oldText).Length);
            instrumented = instrumented.Replace(oldText, newText, StringComparison.Ordinal);
        }
    }

    public static ProcessResult Execute(string module, OptimizationLevel level, string input = "")
    {
        using var directory = new TempDirectory();
        string executable = directory.PathOf("program.exe");
        new NativeBackend(Toolchain.Value).Build(module, level, executable);
        return NativeProgram.Execute(executable, input);
    }
}
