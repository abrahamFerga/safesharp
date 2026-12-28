namespace SafeSharp.IntegrationTests;

/// <summary>ADR-0056: threads that outlive a call, many times, because each run can have another order.</summary>
public class StartedThreadTests
{
    private const int Rounds = 30;

    [Theory]
    [InlineData("channel_threads", 0)]
    [InlineData("channel_threads", 3)]
    [InlineData("started_threads", 0)]
    [InlineData("started_threads", 3)]
    public void The_order_of_the_threads_changes_nothing(string fixture, int level)
    {
        string path = Path.Combine(AppContext.BaseDirectory, "fixtures", "differential", "m9", $"{fixture}.cs");
        string expected = Fixture.Load("differential")[fixture].ExpectedOutput;
        using var directory = new TempDirectory();
        string executable = SafeSharpCli.Build(path, directory.PathOf(HostTarget.Executable("program")), level);

        for (int i = 0; i < Rounds; i++)
        {
            var result = NativeProgram.Execute(executable);
            Assert.Equal((0, expected.ReplaceLineEndings("\n"), ""), (result.ExitCode, result.StandardOutput.ReplaceLineEndings("\n"), result.StandardError));
        }
    }
}
