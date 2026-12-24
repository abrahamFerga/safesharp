using System.Buffers.Binary;
using System.Globalization;
using System.Text.RegularExpressions;
using SafeSharp.Backend.LLVM;
using SafeSharp.Frontend.Roslyn;

namespace SafeSharp.IntegrationTests;

public class LlvmToolchainTests
{
    private static readonly NativeToolchain Toolchain = NativeToolchain.Locate();

    [Fact]
    public void Verifier_rejects_malformed_modules()
    {
        var backend = new NativeBackend(Toolchain);

        backend.Verify("define i32 @main() {\n  ret i32 0\n}\n");
        Assert.Throws<ToolchainException>(() => backend.Verify("define i32 @main() {\n  ret i1 true\n}\n"));

        // Well-formed syntax whose use is not dominated by its definition: caught by the verifier pass, not the parser.
        var error = Assert.Throws<ToolchainException>(() => backend.Verify("""
            define i32 @f(i1 %c) {
            entry:
              br i1 %c, label %a, label %b
            a:
              %x = add i32 1, 2
              br label %b
            b:
              ret i32 %x
            }

            """));
        Assert.Contains("does not dominate all uses", error.Message);
    }

    [Theory]
    [InlineData(OptimizationLevel.O0)]
    [InlineData(OptimizationLevel.O3)]
    public void Build_verifies_the_module_before_compiling_it(OptimizationLevel level)
    {
        using var directory = new TempDirectory();

        var error = Assert.Throws<ToolchainException>(
            () => new NativeBackend(Toolchain).Build("define i32 @main() {\n  ret i1 true\n}\n", level, directory.PathOf("p.exe")));

        Assert.StartsWith($"{HostTarget.Executable("opt")} failed", error.Message);
        Assert.Empty(Directory.GetFileSystemEntries(directory.Root));
    }

    [Theory]
    [InlineData(NativeTarget.WindowsX64)]
    [InlineData(NativeTarget.LinuxX64)]
    public void Data_layout_matches_the_installed_llvm(NativeTarget target)
    {
        using var directory = new TempDirectory();
        string module = directory.Write("p.ll", $"target triple = \"{target.Triple}\"\n");

        var result = Tool(Toolchain.Opt, "-passes=verify", "-S", module, "-o", "-");

        Assert.True(result.Succeeded, result.AllOutput);
        Assert.Contains($"target datalayout = \"{target.DataLayout}\"", result.StandardOutput);
    }

    /// <summary>All functions of the runtime of both targets, so that a host also finds what is wrong in the one of the other.</summary>
    [Theory]
    [InlineData(NativeTarget.WindowsX64, false)]
    [InlineData(NativeTarget.WindowsX64, true)]
    [InlineData(NativeTarget.LinuxX64, false)]
    [InlineData(NativeTarget.LinuxX64, true)]
    public void The_host_tools_verify_and_compile_the_whole_runtime_of_each_target(NativeTarget target, bool hasThreads)
    {
        var runtime = new LlvmRuntime(target, hasThreads);
        foreach (string name in LlvmRuntime.Names(target))
        {
            runtime.Use(name);
        }

        var text = new System.Text.StringBuilder($"target datalayout = \"{target.DataLayout}\"\ntarget triple = \"{target.Triple}\"\n");
        runtime.Emit(text);
        using var directory = new TempDirectory();
        string module = directory.Write("p.ll", text.ToString());

        // The functions are internal and nobody calls them, but llc compiles them all the same.
        foreach (string level in new[] { "-O0", "-O3" })
        {
            var result = Tool(Toolchain.Llc, level, "-filetype=obj", "-relocation-model=pic", module, "-o", directory.PathOf("p.o"));
            Assert.True(result.Succeeded, result.AllOutput);
        }
    }

    /// <summary>
    /// The modules of both targets for examples/m1/Return42.cs pass the verifier of the host's opt, and its llc turns them
    /// into objects of the target: COFF for Windows, ELF for Linux. Linking needs the target's own system.
    /// </summary>
    [Theory]
    [InlineData(NativeTarget.WindowsX64)]
    [InlineData(NativeTarget.LinuxX64)]
    public void The_host_tools_verify_and_compile_the_module_of_each_target(NativeTarget target)
    {
        using var directory = new TempDirectory();
        string module = directory.Write("p.ll", Emit(Path.Combine(AppContext.BaseDirectory, "examples", "m1", "Return42.cs"), target));
        new NativeBackend(Toolchain).Verify(File.ReadAllText(module));

        var result = Tool(Toolchain.Llc, "-O0", "-filetype=obj", "-relocation-model=pic", module, "-o", directory.PathOf("p.o"));

        Assert.True(result.Succeeded, result.AllOutput);
        byte[] image = File.ReadAllBytes(directory.PathOf("p.o"));
        if (target == NativeTarget.WindowsX64)
        {
            Assert.Equal(0x8664, BinaryPrimitives.ReadUInt16LittleEndian(image)); // IMAGE_FILE_MACHINE_AMD64
        }
        else
        {
            var elf = ElfFile.Read(image);
            Assert.Equal((ElfFile.Relocatable, ElfFile.X86_64), (elf.Type, elf.Machine));
        }
    }

    /// <summary>
    /// Linux does not probe the stack by default. With the attribute of every Linux function, the frame of
    /// fixtures/differential/m1/large_frame.cs is allocated one page at a time, and each page is written.
    /// </summary>
    [Fact]
    public void Linux_functions_allocate_large_frames_page_by_page()
    {
        using var directory = new TempDirectory();
        string module = directory.Write(
            "p.ll", Emit(Path.Combine(AppContext.BaseDirectory, "fixtures", "differential", "m1", "large_frame.cs"), NativeTarget.LinuxX64));
        string windows = directory.Write(
            "w.ll", Emit(Path.Combine(AppContext.BaseDirectory, "fixtures", "differential", "m1", "large_frame.cs"), NativeTarget.WindowsX64));

        var result = Tool(Toolchain.Llc, "-O0", "-filetype=asm", "-relocation-model=pic", module, "-o", "-");

        Assert.True(result.Succeeded, result.AllOutput);
        var allocations = Regex.Matches(result.StandardOutput, @"\tsubq\t\$(\d+), %rsp\b").Select(m => int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture)).ToArray();
        Assert.True(allocations.Count(size => size == 4096) >= 5, string.Join(", ", allocations)); // The frame has about 22 KB.
        Assert.All(allocations, size => Assert.InRange(size, 1, 4096));
        Assert.Equal(
            allocations.Count(size => size == 4096),
            Regex.Count(result.StandardOutput, @"\tsubq\t\$4096, %rsp[^\n]*\n(?:\t\.cfi_[^\n]*\n)?\tmovq\t\$0, \(%rsp\)\n"));

        // The same frame on Windows, for comparison: one allocation, which __chkstk has probed before.
        var reference = Tool(Toolchain.Llc, "-O0", "-filetype=asm", windows, "-o", "-");
        Assert.True(reference.Succeeded, reference.AllOutput);
        Assert.Contains("__chkstk", reference.StandardOutput);
    }

    /// <summary>
    /// The optimizer may add attributes, but it must keep the probes on every function that remains, and llc at O3 must
    /// still allocate a large frame one page at a time. Every fixture that builds for Linux today folds into main at O3,
    /// so the program is made here: Walk keeps two structs of 4,000 bytes in memory, because references to them escape
    /// into the recursion.
    /// </summary>
    [Fact]
    public void Linux_stack_probes_survive_the_optimizer()
    {
        using var directory = new TempDirectory();
        string module = directory.Write("p.ll", Emit(directory.Write("p.cs", LargeFramesAtO3), NativeTarget.LinuxX64));

        var result = Tool(Toolchain.Opt, "-passes=default<O3>", "-S", module, "-o", "-");

        Assert.True(result.Succeeded, result.AllOutput);
        var groups = Regex.Matches(result.StandardOutput, @"^attributes (#\d+) = \{ (.*) \}$", RegexOptions.Multiline)
            .ToDictionary(m => m.Groups[1].Value, m => m.Groups[2].Value);
        var defines = Regex.Matches(result.StandardOutput, @"^define .* (#\d+) \{$", RegexOptions.Multiline).Select(m => m.Groups[1].Value).ToArray();
        Assert.Equal(Regex.Count(result.StandardOutput, "^define ", RegexOptions.Multiline), defines.Length);
        Assert.Contains("@\"Program.Walk(", result.StandardOutput);
        Assert.All(defines, group => Assert.Contains("\"probe-stack\"=\"inline-asm\"", groups[group]));

        var assembly = Tool(Toolchain.Llc, "-O3", "-filetype=asm", "-relocation-model=pic", directory.Write("o.ll", result.StandardOutput), "-o", "-");

        Assert.True(assembly.Succeeded, assembly.AllOutput);
        var allocations = Regex.Matches(assembly.StandardOutput, @"\tsubq\t\$(\d+), %rsp\b").Select(m => int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture)).ToArray();
        Assert.All(allocations, size => Assert.InRange(size, 1, 4096));
        int pages = Regex.Count(assembly.StandardOutput, @"\tsubq\t\$4096, %rsp[^\n]*\n(?:\t\.cfi_[^\n]*\n)?\tmovq\t\$0, \(%rsp\)\n");
        Assert.True(pages >= 1, string.Join(", ", allocations)); // Walk's frame has about 8 KB.
        Assert.Equal(allocations.Count(size => size == 4096), pages);
    }

    private static readonly string LargeFramesAtO3 = $$"""
        struct Big
        {
        {{string.Join("\n", Enumerable.Range(0, 1000).Select(i => $"    public int F{i};"))}}
        }

        static class Program
        {
            static int Walk(ref Big parent, int n)
            {
                if (n < 2) return parent.F0 + parent.F999 + n;
                Big mine = parent;
                mine.F999 = mine.F999 + n;
                Big other = mine;
                other.F0 = n;
                return Walk(ref mine, n - 1) + Walk(ref other, n - 2);
            }

            static int Main()
            {
                Big b = new Big();
        {{string.Join("\n", Enumerable.Range(0, 1000).Select(i => $"        b.F{i} = {i};"))}}
                return Walk(ref b, 20) & 63;
            }
        }

        """;

    private static string Emit(string source, NativeTarget target)
    {
        var result = RoslynFrontend.Compile(source, File.ReadAllBytes(source));
        Assert.Empty(result.Diagnostics);
        return LlvmEmitter.Emit(result.Program!, Path.GetFileName(source), target);
    }

    /// <summary>
    /// Runs opt or llc of the host as the backend does on Linux: without the caller's environment. On Windows, opt and llc
    /// write text to standard output in text mode, with \r\n; the output is returned with \n, so that the patterns above
    /// work on both hosts.
    /// </summary>
    private static ProcessResult Tool(string tool, params string[] arguments)
    {
        using var work = new TempDirectory();
        var result = ProcessRunner.Run(tool, arguments, TimeSpan.FromSeconds(60), work.Root, environment =>
        {
            if (!HostTarget.IsWindows)
            {
                NativeBackend.LinuxEnvironment(environment, work.Root);
            }
        });
        return result with { StandardOutput = result.StandardOutput.ReplaceLineEndings("\n") };
    }
}
