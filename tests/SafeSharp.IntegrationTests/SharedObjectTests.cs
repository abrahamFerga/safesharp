using SafeSharp.Backend.LLVM;

namespace SafeSharp.IntegrationTests;

/// <summary>ADR-0054: what the fixtures <c>shared_*</c> cannot show, because the checked heap runs them.</summary>
public class SharedObjectTests
{
    /// <summary>Freeing a chain may not need stack in proportion to its length.</summary>
    [Fact]
    public void Long_chains_need_no_stack()
    {
        string program = Read("shared_chains.cs");
        string longer = program.Replace("Length = 20000;", "Length = 1000000;", StringComparison.Ordinal);
        Assert.NotEqual(program, longer);
        using var directory = new TempDirectory();

        var result = DifferentialResult.Run(directory.Write("p.cs", longer));

        Assert.StartsWith("exit 0, output '1000003", result.Managed, StringComparison.Ordinal);
        Assert.Equal(new DifferentialResult(result.Managed, result.Managed, result.Managed), result);
    }

    /// <summary>
    /// A known limit, and not a wish: nothing frees a circle that the program does not open. For each of the 100 circles that stay, these
    /// are the two persons with their shares, locks and contents.
    /// </summary>
    [Theory]
    [InlineData(OptimizationLevel.O0)]
    [InlineData(OptimizationLevel.O3)]
    public void A_circle_that_stays_closed_is_never_freed(OptimizationLevel level)
    {
        string program = Read("shared_circle.cs");
        string closed = program.Replace("            parent.Value.Friend.Change(ref part);\n", "", StringComparison.Ordinal);
        Assert.NotEqual(program, closed);
        using var directory = new TempDirectory();

        var opened = CheckedHeap.Run(directory.Write("opened.cs", program), level);
        var run = CheckedHeap.Run(directory.Write("closed.cs", closed), level);

        Assert.Equal((0, 0), (opened.Process.ExitCode, run.Process.ExitCode));
        Assert.Equal(opened.Allocated, opened.Freed);
        Assert.Equal(800, run.Allocated - run.Freed);
    }

    private static string Read(string fixture) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures", "differential", "m9", fixture)).ReplaceLineEndings("\n");
}
