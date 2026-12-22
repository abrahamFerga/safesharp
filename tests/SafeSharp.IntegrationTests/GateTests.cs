using System.Buffers.Binary;
using System.Reflection.PortableExecutable;
using System.Text;
using SafeSharp.Backend.LLVM;

namespace SafeSharp.IntegrationTests;

/// <summary>The M1 to M6 acceptance contracts of docs/04-roadmap.md, on unchanged example sources.</summary>
public class GateTests
{
    public static TheoryData<string, int> Examples => new()
    {
        { "m1/Return42.cs", 42 }, { "m1/Sum.cs", 55 }, { "m2/Box.cs", 42 }, { "m3/Arguments.cs", 42 }, { "m3/Scope.cs", 42 },
        { "m4/Entities.cs", 42 }, { "m4/Primes.cs", 42 }, { "m5/Calculator.cs", 5 }, { "m5/WordCount.cs", 0 }, { "m5/Particles.cs", 0 },
        { "m6/SearchTree.cs", 1 }, { "m6/Scheduler.cs", 0 },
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
        File.Copy(source, directory.PathOf("managed/Program.cs"));
        directory.Write("managed/global.json", $$"""{ "sdk": { "version": "{{ManagedOracle.SdkVersion}}" } }""");
        directory.Write("managed/app.csproj", """
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                <OutputType>Exe</OutputType>
                <TargetFramework>net10.0</TargetFramework>
                <LangVersion>12.0</LangVersion>
                <Nullable>enable</Nullable>
                <ImplicitUsings>disable</ImplicitUsings>
                <CheckForOverflowUnderflow>false</CheckForOverflowUnderflow>
              </PropertyGroup>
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
            var run = ProcessRunner.Run(executable, [], NativeProgram.TimeLimit, input: NativeProgram.ToBytes(input), configureEnvironment: environment =>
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
    /// numbers; and what glibc's and GCC's start files bring. memset, memcpy and memmove are not on the list: none of the
    /// examples and fixtures imports them at O0 or O3 (ADR-0015).
    /// </summary>
    internal static readonly HashSet<string> LinuxImports =
    [
        "calloc", "free", "mallopt", "write", "read", "_exit", "signal", "poll", "__errno_location",
        "pthread_attr_init", "pthread_attr_setstacksize", "pthread_attr_setguardsize", "pthread_create", "pthread_join",
        "fmod", "fmodf",
        "__libc_start_main", "__cxa_finalize", "__gmon_start__", "_ITM_registerTMCloneTable", "_ITM_deregisterTMCloneTable",
    ];

    /// <summary>A runtime could be loaded dynamically or linked statically; its names would then be in the image.</summary>
    private static readonly string[] DotNetNames =
        ["hostfxr", "hostpolicy", "coreclr", "clrjit", "mscoree", "System.Private.CoreLib", "RhpNewFast", "RhpGcAlloc"];

    /// <summary>With the line ends that .NET and SafeSharp write on this host, whatever a checkout uses.</summary>
    private static string ReadIfExists(string path) =>
        File.Exists(path) ? File.ReadAllText(path).ReplaceLineEndings(HostTarget.LineEnd) : "";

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
