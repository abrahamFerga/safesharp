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

    /// <summary>Not a fixture: on .NET, the runtime itself reports an exception of another thread.</summary>
    [Fact]
    public void An_error_on_a_started_thread_ends_the_program()
    {
        using var directory = new TempDirectory();
        string source = directory.Write("p.cs", """
            using System;
            using SafeSharp;

            /// <summary>An error on a started thread ends the program, although the first one waits for something that never comes.</summary>
            static class Program
            {
                static int Main()
                {
                    Console.WriteLine("before");
                    var never = new Channel<int>(1);
                    using var worker = Threads.Start(new Wrong { Index = 3 });
                    never.Receive(out int number);
                    Console.WriteLine(number);
                    return 0;
                }
            }

            struct Wrong : IJob
            {
                public int Index;

                public void Run()
                {
                    var numbers = new int[3];
                    numbers[Index] = 1;
                }
            }
            """);
        string assembly = directory.PathOf("managed.dll");
        Assert.True(ManagedOracle.Compile(source, assembly).Succeeded);
        var managed = ManagedOracle.Execute(assembly);
        Assert.NotEqual(0, managed.ExitCode);
        Assert.Equal("before\n", managed.StandardOutput.ReplaceLineEndings("\n"));
        Assert.Contains("System.IndexOutOfRangeException", managed.StandardError);

        foreach (int level in new[] { 0, 3 })
        {
            string executable = SafeSharpCli.Build(source, directory.PathOf(HostTarget.Executable($"program{level}")), level);
            for (int i = 0; i < Rounds; i++)
            {
                var result = NativeProgram.Execute(executable);
                Assert.Equal((134, "before\n", "safesharp: p.cs:25: index out of range\n"), (result.ExitCode, result.StandardOutput.ReplaceLineEndings("\n"), result.StandardError.ReplaceLineEndings("\n")));
            }
        }
    }
}
