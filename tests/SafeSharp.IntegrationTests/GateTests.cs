using System.Buffers.Binary;
using System.Reflection.PortableExecutable;
using System.Text;
using SafeSharp.Backend.LLVM;

namespace SafeSharp.IntegrationTests;

/// <summary>The M1 to M9 acceptance contracts of docs/04-roadmap.md, on unchanged example sources.</summary>
public class GateTests
{
    public static TheoryData<string, int> Examples => new()
    {
        { "m1/Return42.cs", 42 }, { "m1/Sum.cs", 55 }, { "m2/Box.cs", 42 }, { "m3/Arguments.cs", 42 }, { "m3/Scope.cs", 42 },
        { "m4/Entities.cs", 42 }, { "m4/Primes.cs", 42 }, { "m5/Calculator.cs", 5 }, { "m5/WordCount.cs", 0 }, { "m5/Particles.cs", 0 },
        { "m6/SearchTree.cs", 1 }, { "m6/Scheduler.cs", 0 }, { "m7/Route.cs", 0 }, { "m7/Measurements.cs", 0 }, { "m7/Life.cs", 0 }, { "m7/Workshop.cs", 3 }, { "m7/Report.cs", 4 }, { "m7/Ledger", 3 }, { "m8/Warehouse.cs", 0 }, { "m8/Settings.cs", 1 },
        { "m9/Formulas.cs", 3 }, { "m9/Symbols.cs", 0 },
        { "self-hosting/ReferenceLiveness.cs", 0 },
    };

    [Theory]
    [MemberData(nameof(Examples))]
    public void Same_source_runs_under_dotnet_build_and_as_a_native_executable(string example, int expected)
    {
        string source = Path.Combine(AppContext.BaseDirectory, "examples", example);
        string input = ReadIfExists(Path.ChangeExtension(source, ".input.txt"));
        string output = ReadIfExists(Path.ChangeExtension(source, ".output.txt"));
        using var directory = new TempDirectory();

        // Managed half: an ordinary project built by the pinned SDK, outside this repository's build settings.
        Directory.CreateDirectory(directory.PathOf("managed"));
        if (Directory.Exists(source))
        {
            foreach (string file in ManagedOracle.Sources(source))
            {
                string copy = directory.PathOf(Path.Combine("managed", Path.GetRelativePath(source, file)));
                Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
                File.Copy(file, copy);
            }
        }
        else
        {
            File.Copy(source, directory.PathOf("managed/Program.cs"));
        }

        directory.Write("managed/global.json", $$"""{ "sdk": { "version": "{{ManagedOracle.SdkVersion}}" } }""");
        directory.Write("managed/app.csproj", $$"""
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                <OutputType>Exe</OutputType>
                <TargetFramework>net11.0</TargetFramework>
                <LangVersion>15.0</LangVersion>
                <Nullable>enable</Nullable>
                <ImplicitUsings>disable</ImplicitUsings>
                <CheckForOverflowUnderflow>false</CheckForOverflowUnderflow>
              </PropertyGroup>
              <ItemGroup>
                <Reference Include="{{ManagedOracle.Core}}" />
              </ItemGroup>
            </Project>
            """);
        var build = ProcessRunner.Run(
            ManagedOracle.DotNet, ["build", "-o", "out", "--nologo"], TimeSpan.FromMinutes(3), directory.PathOf("managed"));
        Assert.True(build.Succeeded, build.AllOutput);
        var managed = ManagedOracle.Execute(directory.PathOf("managed/out/app.dll"), input);
        Assert.Equal((expected, output, ""), (managed.ExitCode, managed.StandardOutput, managed.StandardError));

        // Native half, through every command.
        Assert.Equal(0, SafeSharpCli.Run("check", source).ExitCode);
        Assert.Equal(0, SafeSharpCli.Run("emit-mir", source, "-o", directory.PathOf("program.mir")).ExitCode);
        Assert.Contains("Program.Main() ", File.ReadAllText(directory.PathOf("program.mir")));
        Assert.Equal(0, SafeSharpCli.Run("emit-llvm", source, "-o", directory.PathOf("program.ll")).ExitCode);
        Assert.Contains("define i32 @main()", File.ReadAllText(directory.PathOf("program.ll")));

        foreach (int optimization in new[] { 0, 3 })
        {
            string executable = SafeSharpCli.Build(source, directory.PathOf(HostTarget.Executable($"program{optimization}")), optimization);
            if (HostTarget.IsWindows)
            {
                AssertIndependentOfDotNet(executable);
            }
            else
            {
                AssertLinuxExecutable(executable);
            }

            // No PATH, DOTNET_ROOT or anything else through which a runtime could be found. Windows needs SystemRoot.
            var run = NativeProgram.Run(executable, [], NativeProgram.TimeLimit, input: NativeProgram.ToBytes(input), configureEnvironment: environment =>
            {
                string? systemRoot = HostTarget.IsWindows ? environment["SystemRoot"] : null;
                environment.Clear();
                if (HostTarget.IsWindows)
                {
                    environment["SystemRoot"] = systemRoot;
                }
            });
            Assert.Equal((expected, output, "", false), (run.ExitCode, run.StandardOutput, run.StandardError, run.TimedOut));
        }
    }

    /// <summary>
    /// What a Linux executable may import: the functions of the runtime of ADR-0015 and __errno_location, through which
    /// the runtime reads errno; the C library's fmod and fmodf, which LLVM calls for the remainder of floating-point
    /// numbers; its memset and memcpy, which LLVM calls at O3 instead of a loop that gives every element of an array the same bytes, or
    /// that copies text; and what glibc's and GCC's start files bring. memmove is not on the list: none of the examples imports it (ADR-0015).
    /// </summary>
    internal static readonly HashSet<string> LinuxImports =
    [
        "calloc", "free", "mallopt", "write", "read", "_exit", "signal", "poll", "getrandom", "__errno_location",
        "pthread_attr_init", "pthread_attr_setstacksize", "pthread_attr_setguardsize", "pthread_create", "pthread_join",
        "pthread_self", "pthread_mutex_lock", "pthread_mutex_unlock", "pthread_cond_wait", "pthread_cond_broadcast",
        "fmod", "fmodf", "memset", "memcpy",
        "__libc_start_main", "__cxa_finalize", "__gmon_start__", "_ITM_registerTMCloneTable", "_ITM_deregisterTMCloneTable",
    ];

    /// <summary>A runtime could be loaded dynamically or linked statically; its names would then be in the image.</summary>
    private static readonly string[] DotNetNames =
        ["hostfxr", "hostpolicy", "coreclr", "clrjit", "mscoree", "System.Private.CoreLib", "RhpNewFast", "RhpGcAlloc"];

    /// <summary>With the line ends that .NET and SafeSharp write on this host, whatever a checkout uses.</summary>
    internal static string ReadIfExists(string path) =>
        File.Exists(path) ? File.ReadAllText(path).ReplaceLineEndings(HostTarget.LineEnd) : "";

    /// <summary>
    /// Two checks of the Linux gate that no executable of the suite fails: a segment that is both writable and executable,
    /// and an executable without DF_1_PIE. Each case changes one bit of a real executable, which the gate accepts as it is.
    /// </summary>
    [Theory]
    [InlineData("writable code")]
    [InlineData("no PIE flag")]
    public void The_linux_gate_refuses_writable_code_and_a_missing_pie_flag(string change)
    {
        HostTarget.RequireLinux("executables for Linux");
        using var directory = new TempDirectory();
        string executable = SafeSharpCli.Build(Path.Combine(AppContext.BaseDirectory, "examples", "m1", "Return42.cs"), directory.PathOf("program"), 0);
        AssertLinuxExecutable(executable);

        byte[] image = File.ReadAllBytes(executable);
        if (change == "writable code")
        {
            MakeCodeWritable(image);
        }
        else
        {
            ClearPieFlag(image);
        }

        string changed = directory.PathOf("changed");
        File.WriteAllBytes(changed, image);

        var failure = Assert.ThrowsAny<Xunit.Sdk.XunitException>(() => AssertLinuxExecutable(changed));
        Assert.Contains(change == "writable code" ? "writable and executable" : "DF_1_PIE", failure.Message);
    }

    /// <summary>Adds PF_W to the first loadable segment with PF_X, in the program headers of an ELF64 image.</summary>
    private static void MakeCodeWritable(byte[] image)
    {
        foreach (int header in ProgramHeaders(image))
        {
            uint flags = BinaryPrimitives.ReadUInt32LittleEndian(image.AsSpan(header + 4));
            if (BinaryPrimitives.ReadUInt32LittleEndian(image.AsSpan(header)) == ElfFile.Load && (flags & ElfFile.Executable) != 0)
            {
                BinaryPrimitives.WriteUInt32LittleEndian(image.AsSpan(header + 4), flags | ElfFile.Writable);
                return;
            }
        }

        Assert.Fail("no executable segment");
    }

    /// <summary>Clears DF_1_PIE in the DT_FLAGS_1 entry of the dynamic segment.</summary>
    private static void ClearPieFlag(byte[] image)
    {
        int dynamic = ProgramHeaders(image).Single(h => BinaryPrimitives.ReadUInt32LittleEndian(image.AsSpan(h)) == ElfFile.DynamicSegment);
        int start = checked((int)BinaryPrimitives.ReadUInt64LittleEndian(image.AsSpan(dynamic + 8)));
        int size = checked((int)BinaryPrimitives.ReadUInt64LittleEndian(image.AsSpan(dynamic + 32)));
        for (int entry = start; entry + 16 <= start + size; entry += 16)
        {
            ulong value = BinaryPrimitives.ReadUInt64LittleEndian(image.AsSpan(entry + 8));
            if (BinaryPrimitives.ReadInt64LittleEndian(image.AsSpan(entry)) == ElfFile.Flags1Tag && (value & ElfFile.PieFlag1) != 0)
            {
                BinaryPrimitives.WriteUInt64LittleEndian(image.AsSpan(entry + 8), value & ~ElfFile.PieFlag1);
                return;
            }
        }

        Assert.Fail("no DF_1_PIE");
    }

    /// <summary>The offsets of the program headers: e_phoff, e_phentsize and e_phnum of the ELF64 header.</summary>
    private static IEnumerable<int> ProgramHeaders(byte[] image)
    {
        int first = checked((int)BinaryPrimitives.ReadUInt64LittleEndian(image.AsSpan(0x20)));
        int size = BinaryPrimitives.ReadUInt16LittleEndian(image.AsSpan(0x36));
        int count = BinaryPrimitives.ReadUInt16LittleEndian(image.AsSpan(0x38));
        return Enumerable.Range(0, count).Select(i => first + i * size);
    }

    /// <summary>The checks of ADR-0015 on a position-independent executable that needs only glibc.</summary>
    internal static void AssertLinuxExecutable(string executable)
    {
        byte[] image = File.ReadAllBytes(executable);
        var elf = ElfFile.Read(image);
        Assert.Equal((ElfFile.SharedObject, ElfFile.X86_64), (elf.Type, elf.Machine));
        Assert.Equal("/lib64/ld-linux-x86-64.so.2", elf.Interpreter);

        // --as-needed keeps libm exactly if something calls into it. libgcc_s and every other library are excluded.
        var undefined = elf.DynamicSymbols.Where(s => s.IsUndefined).Select(s => s.Name).ToHashSet();
        string[] libraries = undefined.Overlaps(["fmod", "fmodf"]) ? ["libc.so.6", "libm.so.6"] : ["libc.so.6"];
        Assert.Equal(libraries, elf.Needed.Order(StringComparer.Ordinal));
        Assert.Subset(LinuxImports, undefined);

        Assert.False(elf.HasTag(ElfFile.RPathTag), "RPATH");
        Assert.False(elf.HasTag(ElfFile.RunPathTag), "RUNPATH");
        Assert.False(elf.HasTag(ElfFile.TextRelocationsTag) || (elf.Flags(ElfFile.FlagsTag) & ElfFile.TextRelocationsFlag) != 0, "TEXTREL");
        Assert.True(
            elf.HasTag(ElfFile.BindNowTag) || (elf.Flags(ElfFile.FlagsTag) & ElfFile.BindNowFlag) != 0 || (elf.Flags(ElfFile.Flags1Tag) & ElfFile.NowFlag1) != 0,
            "BIND_NOW");
        Assert.Equal(0u, Assert.Single(elf.Segments, s => s.Type == ElfFile.GnuStack).Flags & ElfFile.Executable);
        Assert.Single(elf.Segments, s => s.Type == ElfFile.GnuRelro);
        const uint writableCode = ElfFile.Writable | ElfFile.Executable;
        Assert.False(elf.Segments.Any(s => s.Type == ElfFile.Load && (s.Flags & writableCode) == writableCode), "a loadable segment is writable and executable");
        Assert.True((elf.Flags(ElfFile.Flags1Tag) & ElfFile.PieFlag1) != 0, "DT_FLAGS_1 lacks DF_1_PIE: not linked as a position-independent executable");

        string text = Encoding.Latin1.GetString(image);
        Assert.All(DotNetNames, name => Assert.DoesNotContain(name, text, StringComparison.OrdinalIgnoreCase));
    }

    private static void AssertIndependentOfDotNet(string executable)
    {
        using var reader = new PEReader(File.OpenRead(executable));
        var headers = reader.PEHeaders;
        Assert.Equal(Machine.Amd64, headers.CoffHeader.Machine);
        Assert.Null(headers.CorHeader);
        Assert.False(reader.HasMetadata);
        Assert.Equal(0, headers.PEHeader!.DelayImportTableDirectory.Size);
        Assert.Equal(64ul * 1024 * 1024, headers.PEHeader.SizeOfStackReserve);
        Assert.Equal(["KERNEL32.DLL"], ImportedLibraries(reader).Select(n => n.ToUpperInvariant()));

        // A runtime could also be loaded dynamically or linked statically; its names would then be in the image.
        string image = Encoding.Latin1.GetString(File.ReadAllBytes(executable));
        Assert.All(DotNetNames, name => Assert.DoesNotContain(name, image, StringComparison.OrdinalIgnoreCase));
    }

    private static List<string> ImportedLibraries(PEReader reader)
    {
        const int DescriptorSize = 20;
        const int NameOffset = 12;
        var names = new List<string>();
        for (int rva = reader.PEHeaders.PEHeader!.ImportTableDirectory.RelativeVirtualAddress; ; rva += DescriptorSize)
        {
            byte[] descriptor = [.. reader.GetSectionData(rva).GetContent(0, DescriptorSize)];
            int name = BinaryPrimitives.ReadInt32LittleEndian(descriptor.AsSpan(NameOffset));
            if (name == 0)
            {
                return names;
            }

            names.Add(string.Concat(reader.GetSectionData(name).GetContent().TakeWhile(b => b != 0).Select(b => (char)b)));
        }
    }
}
