using SafeSharp.Backend.LLVM;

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

        Assert.StartsWith("opt.exe failed", error.Message);
        Assert.Empty(Directory.GetFileSystemEntries(directory.Root));
    }

    [Fact]
    public void Data_layout_matches_the_installed_llvm()
    {
        using var directory = new TempDirectory();
        string module = directory.Write("p.ll", $"target triple = \"{LlvmEmitter.TargetTriple}\"\n");

        var result = ProcessRunner.Run(Toolchain.Opt, ["-passes=verify", "-S", module, "-o", "-"], TimeSpan.FromSeconds(30));

        Assert.True(result.Succeeded, result.AllOutput);
        Assert.Contains($"target datalayout = \"{LlvmEmitter.DataLayout}\"", result.StandardOutput);
    }
}
