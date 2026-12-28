using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using SafeSharp.Backend.LLVM;

namespace SafeSharp.IntegrationTests;

/// <summary>
/// Connections to other programs, see ADR-0057. What a program can do with both sides itself is in the fixtures
/// <c>connect_both_sides</c> and <c>connect_addresses</c>.
/// </summary>
public class ConnectTests
{
    /// <summary>Reads a port and a time limit, and says what became of a connection there.</summary>
    private const string Dial = """
        using System;
        using SafeSharp;

        static class Program
        {
            static int Read()
            {
                int number = 0;
                foreach (char c in Console.ReadLine() ?? "")
                {
                    number = number * 10 + c - '0';
                }

                return number;
            }

            static int Main()
            {
                int port = Read();
                int timeout = Read();
                using var connection = Connection.Open("127.0.0.1", port, timeout, out var error);
                Console.Write($"{connection != null} {(int)error}");
                return 0;
            }
        }
        """;

    /// <summary>More connections than a program may have open at once, some of which nobody accepts.</summary>
    private const string Many = """
        using System;
        using SafeSharp;

        static class Program
        {
            static int Main()
            {
                int port;
                using (var listener = Listener.Open("127.77.0.1", 0, 10000, out _))
                {
                    if (listener == null)
                    {
                        return 1;
                    }

                    port = listener.Port;
                    for (int i = 0; i < 400; i++)
                    {
                        using var client = Connection.Open("127.77.0.1", port, 10000, out var error);
                        using var server = listener.Accept(out var other);
                        if (client == null || server == null)
                        {
                            Console.Write($"{i}: {(int)error} {(int)other}");
                            return 2;
                        }
                    }
                }

                for (int i = 0; i < 400; i++)
                {
                    using var client = Connection.Open("127.77.0.1", port, 10000, out var error);
                    if (error != IoError.Refused)
                    {
                        Console.Write($"{i}: {(int)error}");
                        return 3;
                    }
                }

                Console.Write("done");
                return 0;
            }
        }
        """;

    /// <summary>The other side goes first: once without reading what was sent, which resets the connection.</summary>
    private const string Finish = """
        using System;
        using SafeSharp;

        static class Program
        {
            static int Main()
            {
                using var listener = Listener.Open(0, 2000, out _);
                if (listener == null)
                {
                    return 1;
                }

                Reset(in listener);
                Both(in listener);
                return 0;
            }

            static void Reset(in Listener listener)
            {
                var bytes = new byte[10];
                using var client = Connection.Open("127.0.0.1", listener.Port, 2000, out _);
                if (client == null)
                {
                    return;
                }

                client.Write(in bytes, 0, 10, out _);
                Close(in listener); // Unread bytes: the system resets the connection.
                Console.WriteLine($"read {client.Read(ref bytes, 0, 10, out var error)} {(int)error}");
                Console.WriteLine($"finish {client.FinishWriting(out error)} {(int)error}");
                Console.WriteLine($"write {client.Write(in bytes, 0, 1, out error)} {(int)error}");
                Console.WriteLine($"read {client.Read(ref bytes, 0, 10, out error)} {(int)error}");
            }

            static void Close(in Listener listener)
            {
                using var server = listener.Accept(out _);
            }
            static void Both(in Listener listener)
            {
                var bytes = new byte[10];
                using var client = Connection.Open("127.0.0.1", listener.Port, 2000, out _);
                if (client == null)
                {
                    return;
                }

                Close(in listener);
                Console.WriteLine($"read {client.Read(ref bytes, 0, 10, out var error)} {(int)error}");
                Console.WriteLine($"finish {client.FinishWriting(out error)} {(int)error}");
                Console.WriteLine($"finish again {client.FinishWriting(out error)} {(int)error}");
            }
        }
        """;

    /// <summary>.NET for Linux ignores that a connection has already ended. What Windows says then is not known.</summary>
    [Fact]
    public void Finishing_a_connection_that_has_ended_is_no_error()
    {
        HostTarget.RequireLinux("the error of Windows is another one");
        using var directory = new TempDirectory();
        var result = DifferentialResult.Run(directory.Write("Program.cs", Finish));
        Assert.Contains("read 0 5\nfinish True 0\nwrite False 5\nread 0 0\nread 0 0\nfinish True 0\nfinish again True 0\n", result.Managed);
        Assert.Equal((result.Managed, result.Managed), (result.NativeO0, result.NativeO3));
    }

    /// <summary>The client of <c>examples/v02</c> and its server, each as a program of its own.</summary>
    [Fact]
    public void The_client_of_the_examples_talks_to_its_server()
    {
        using var directory = new TempDirectory();
        string server = SafeSharpCli.Build(ApiTests.CopySource(directory), directory.PathOf(HostTarget.Executable("api")), 3);
        string source = Directory.CreateDirectory(directory.PathOf("Client")).FullName;
        string examples = Path.Combine(AppContext.BaseDirectory, "examples", "v02");
        foreach (string file in Directory.GetFiles(Path.Combine(examples, "Client"), "*.cs").Append(Path.Combine(examples, "Api", "Utf8.cs")))
        {
            File.Copy(file, Path.Combine(source, Path.GetFileName(file)));
        }

        string assembly = directory.PathOf("client.dll");
        var compilation = ManagedOracle.Compile(source, assembly);
        Assert.True(compilation.Succeeded, compilation.AllOutput);
        string[] natives = [.. new[] { 0, 3 }.Select(level => SafeSharpCli.Build(source, directory.PathOf(HostTarget.Executable($"client{level}")), level))];

        var start = new ProcessStartInfo(server) { RedirectStandardInput = true, RedirectStandardOutput = true, UseShellExecute = false };
        using var process = Process.Start(start)!;
        using var watchdog = new Timer(_ => process.Kill(), null, TimeSpan.FromMinutes(5), Timeout.InfiniteTimeSpan);
        process.StandardInput.Write("0\n2\n");
        process.StandardInput.Close();
        string port = process.StandardOutput.ReadLine()!.Split(':')[1];

        string large = $"[{string.Join(',', Enumerable.Range(0, 20_000))}]";
        string requests = $"GET /health\nPUT /items/7 {{\"a\":\"ü😀\"}}\nGET /items/7\nGET /items/8\nPOST /format {large}\nGET /health\n";
        string item = "200 {\n  \"a\": \"ü😀\"\n}\n\n";
        string formatted = "200 [\n" + string.Join(",\n", Enumerable.Range(0, 20_000).Select(i => $"  {i}")) + "\n]\n\n";
        string expected = $"200 ok\n\n{item}{item}404 Not Found\n\n{formatted}200 ok\n\n";
        Assert.Equal((0, expected), Ask($"127.0.0.1\n{port}\n{requests}", ManagedOracle.ExecuteInHost));
        foreach (string native in natives)
        {
            Assert.Equal((0, expected), Ask($"127.0.0.1\n{port}\n{requests}", (_, input) => NativeProgram.Execute(native, input)));
        }

        Assert.Equal((0, "200 stopping\n\n"), Ask($"127.0.0.1\n{port}\nPOST /stop\n", (_, input) => NativeProgram.Execute(natives[0], input)));
        process.WaitForExit();
        Assert.Equal(0, process.ExitCode);

        (int, string) Ask(string input, Func<string, string, ProcessResult> run)
        {
            var result = run(assembly, input);
            return (result.ExitCode, result.StandardOutput.ReplaceLineEndings("\n"));
        }
    }

    /// <summary>
    /// Linux does not answer while the queue of a listener is full, so nobody accepts or refuses. Windows refuses then. The port of the
    /// second socket is taken, but it does not listen.
    /// </summary>
    [Fact]
    public void Connecting_ends_after_its_time_and_at_once_if_nobody_listens()
    {
        HostTarget.RequireLinux("Windows refuses connections that the queue has no room for");
        using var directory = new TempDirectory();
        string file = directory.Write("Program.cs", Dial);
        string assembly = directory.PathOf("program.dll");
        Assert.Equal("", ManagedOracle.Compile(file, assembly).AllOutput);
        var programs = new List<Func<string, ProcessResult>> { input => ManagedOracle.ExecuteInHost(assembly, input) };
        foreach (int level in new[] { 0, 3 })
        {
            string native = SafeSharpCli.Build(file, directory.PathOf($"program{level}"), level);
            string windows = WindowsRuntimeOnLinuxTests.Build(Dial, level, FakeWinsock.Source);
            programs.Add(input => NativeProgram.Execute(native, input));
            programs.Add(input => NativeProgram.Execute(windows, input));
        }

        using var full = Bind();
        full.Listen(0);
        var waiting = new List<Socket>();
        for (int i = 0; i < 4; i++)
        {
            var client = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp) { Blocking = false };
            waiting.Add(client);
            Assert.ThrowsAny<SocketException>(() => client.Connect(full.LocalEndPoint!));
        }

        using var closed = Bind();
        foreach (var program in programs)
        {
            var watch = Stopwatch.StartNew();
            Assert.Equal((0, "False 4", ""), Run(program, full, 700));
            Assert.True(watch.ElapsedMilliseconds >= 700, $"only {watch.ElapsedMilliseconds} ms");
            Assert.Equal((0, "False 7", ""), Run(program, closed, 20_000));
        }

        waiting.ForEach(s => s.Dispose());

        static Socket Bind()
        {
            var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
            socket.Bind(new IPEndPoint(IPAddress.Loopback, 0));
            return socket;
        }

        static (int, string, string) Run(Func<string, ProcessResult> program, Socket socket, int timeout)
        {
            var result = program($"{((IPEndPoint)socket.LocalEndPoint!).Port}\n{timeout}\n");
            return (result.ExitCode, result.StandardOutput, result.StandardError);
        }
    }

    [Fact]
    public void No_connection_stays_open()
    {
        HostTarget.RequireLinux("the limit of open files is one of Linux");
        using var directory = new TempDirectory();
        string file = directory.Write("Program.cs", Many);
        foreach (int level in new[] { 0, 3 })
        {
            string native = SafeSharpCli.Build(file, directory.PathOf($"program{level}"), level);
            var limited = ProcessRunner.Run("/bin/sh", ["-c", "ulimit -n 16 && exec \"$0\"", native], NativeProgram.TimeLimit);
            Assert.Equal((0, "done", ""), (limited.ExitCode, limited.StandardOutput, limited.StandardError));
            var windows = NativeProgram.Execute(WindowsRuntimeOnLinuxTests.Build(Many, level, FakeWinsock.Source));
            Assert.Equal((0, "done", ""), (windows.ExitCode, windows.StandardOutput, windows.StandardError));
        }
    }

    /// <summary>
    /// The runtime of Windows on Linux, with a fake of its sockets that uses those of Linux. This checks the logic of the runtime, and not
    /// Windows: that is what the fixtures do there.
    /// </summary>
    [Theory]
    [InlineData("connect_both_sides", 0)]
    [InlineData("connect_both_sides", 3)]
    [InlineData("connect_addresses", 0)]
    [InlineData("connect_addresses", 3)]
    public void The_runtime_of_windows_does_the_same(string name, int level)
    {
        HostTarget.RequireLinux("the module of Windows runs on Linux, with a fake of its sockets");
        string fixture = Path.Combine(AppContext.BaseDirectory, "fixtures", "differential", "m10", name);
        using var expected = System.Text.Json.JsonDocument.Parse(File.ReadAllText(fixture + ".json"));
        var run = NativeProgram.Execute(WindowsRuntimeOnLinuxTests.Build(File.ReadAllText(fixture + ".cs"), level, FakeWinsock.Source));
        Assert.Equal((0, "", expected.RootElement.GetProperty("expectedOutput").GetString()), (run.ExitCode, run.StandardError, run.StandardOutput));
    }
}
