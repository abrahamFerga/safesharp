using System.Buffers.Binary;
using System.Reflection.PortableExecutable;
using System.Text;
using SafeSharp.Backend.LLVM;

namespace SafeSharp.IntegrationTests;

/// <summary>The M1 to M4 acceptance contracts of docs/04-roadmap.md, on unchanged example sources.</summary>
public class GateTests
{
    public static TheoryData<string, int> Examples => new()
    {
        { "m1/Return42.cs", 42 }, { "m1/Sum.cs", 55 }, { "m2/Box.cs", 42 }, { "m3/Arguments.cs", 42 }, { "m3/Scope.cs", 42 },
        { "m4/Entities.cs", 42 }, { "m4/Primes.cs", 42 },
    };

    [Theory]
    [MemberData(nameof(Examples))]
    public void Same_source_runs_under_dotnet_build_and_as_a_native_executable(string example, int expected)
    {
        string source = Path.Combine(AppContext.BaseDirectory, "examples", example);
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
        Assert.Equal(expected, ManagedOracle.Execute(directory.PathOf("managed/out/app.dll")).ExitCode);

        // Native half, through every command.
        Assert.Equal(0, SafeSharpCli.Run("check", source).ExitCode);
        Assert.Equal(0, SafeSharpCli.Run("emit-mir", source, "-o", directory.PathOf("program.mir")).ExitCode);
        Assert.Contains("fn Program.Main() -> i32 entry", File.ReadAllText(directory.PathOf("program.mir")));
        Assert.Equal(0, SafeSharpCli.Run("emit-llvm", source, "-o", directory.PathOf("program.ll")).ExitCode);
        Assert.Contains("define i32 @main()", File.ReadAllText(directory.PathOf("program.ll")));

        foreach (int optimization in new[] { 0, 3 })
        {
            string executable = SafeSharpCli.Build(source, directory.PathOf($"program{optimization}.exe"), optimization);
            AssertIndependentOfDotNet(executable);

            // No PATH, DOTNET_ROOT or anything else through which a runtime could be found.
            var run = ProcessRunner.Run(executable, [], NativeProgram.TimeLimit, configureEnvironment: environment =>
            {
                string? systemRoot = environment["SystemRoot"];
                environment.Clear();
                environment["SystemRoot"] = systemRoot;
            });
            Assert.Equal((expected, "", false), (run.ExitCode, run.AllOutput, run.TimedOut));
        }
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
        Assert.All(
            ["hostfxr", "hostpolicy", "coreclr", "clrjit", "mscoree", "System.Private.CoreLib", "RhpNewFast", "RhpGcAlloc"],
            name => Assert.DoesNotContain(name, image, StringComparison.OrdinalIgnoreCase));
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
