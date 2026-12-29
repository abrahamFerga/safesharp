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

    private const string LockedTwice = """
        using System;
        using SafeSharp;

        // A lambda in a started job changes a lock, and the change gets the same lock through its own share.
        struct Twice : IChange<int>
        {
            public Shared<Locked<int>>? Lock;

            public void Change(ref int content)
            {
                content++;
                var again = new Twice();
                if (Lock != null)
                {
                    Lock.Value.Change(ref again);
                }
            }
        }

        sealed class Job : IJob
        {
            private readonly Shared<Locked<int>> _lock;

            public Job(Shared<Locked<int>> shared)
            {
                _lock = shared;
            }

            public void Run()
            {
                Action change = () =>
                {
                    var twice = new Twice { Lock = _lock };
                    _lock.Value.Change(ref twice);
                };
                change();
            }
        }

        static class Program
        {
            static int Main()
            {
                Console.WriteLine("before");
                using var worker = Threads.Start(new Job(new Shared<Locked<int>>(new Locked<int>(1))));
                return 0;
            }
        }
        """;

    private const string ThrowingLambda = """
        using System;
        using SafeSharp;

        sealed class Job : IJob
        {
            private readonly Shared<string> _name;

            public Job(Shared<string> name)
            {
                _name = name;
            }

            public void Run()
            {
                Func<int, int> check = i => i > 3
                    ? throw new InvalidOperationException($"{_name.Value} {i}")
                    : i;
                for (int i = 0; i < 9; i++)
                {
                    check(i);
                }
            }
        }

        static class Program
        {
            static int Main()
            {
                Console.WriteLine("before");
                using var worker = Threads.Start(new Job(new Shared<string>("job")));
                return 0;
            }
        }
        """;

    /// <summary>The message has the line and the text of the failure on the thread, also in a lambda and for a lock.</summary>
    [Theory]
    [InlineData(LockedTwice, "p.cs:15: this thread has already locked the object", "")]
    [InlineData(ThrowingLambda, "p.cs:16: System.InvalidOperationException: job 4", "System.InvalidOperationException: job 4")]
    public void A_failure_on_a_started_thread_names_its_line(string program, string native, string managed)
    {
        using var directory = new TempDirectory();
        string source = directory.Write("p.cs", program);
        string assembly = directory.PathOf("managed.dll");
        Assert.True(ManagedOracle.Compile(source, assembly).Succeeded);
        var expected = ManagedOracle.Execute(assembly);
        Assert.NotEqual(0, expected.ExitCode);
        Assert.Equal("before\n", expected.StandardOutput.ReplaceLineEndings("\n"));
        Assert.Contains(managed.Length > 0 ? managed : "System.InvalidOperationException", expected.StandardError);

        foreach (int level in new[] { 0, 3 })
        {
            string executable = SafeSharpCli.Build(source, directory.PathOf(HostTarget.Executable($"program{level}")), level);
            var result = NativeProgram.Execute(executable);
            Assert.Equal((134, "before\n", $"safesharp: {native}\n"), (result.ExitCode, result.StandardOutput.ReplaceLineEndings("\n"), result.StandardError.ReplaceLineEndings("\n")));
        }
    }
}
