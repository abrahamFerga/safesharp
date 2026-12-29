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

    /// <summary>Each call keeps one more connection open, until the system gives no more.</summary>
    private const string Exhaust = """
        using System;
        using SafeSharp;

        static class Program
        {
            static IoError Open(int port, int depth)
            {
                if (depth == 1000)
                {
                    return IoError.None;
                }

                using var connection = Connection.Open("127.0.0.1", port, 1000, out var error);
                using var listener = Listener.Open("127.0.0.1", 0, 1000, out var other);
                if (connection != null && listener != null)
                {
                    return Open(port, depth + 1);
                }

                // At most one of them had a last file to open.
                using var second = Listener.Open("127.0.0.1", 0, 1000, out var none);
                Console.WriteLine($"{second == null} {(int)none}");
                using var third = Connection.Open("127.0.0.1", port, 1000, out none);
                Console.WriteLine($"{third == null} {(int)none}");
                return listener == null ? other : error;
            }

            static int Main()
            {
                using var listener = Listener.Open(0, 1000, out _);
                if (listener == null)
                {
                    return 1;
                }

                Console.WriteLine("start"); // The console of .NET opens files of its own for the first line.
                Console.WriteLine((int)Open(listener.Port, 0));
                return 0;
            }
        }
        """;

    /// <summary>The longest time limit: more microseconds than an int has.</summary>
    private const string Patient = """
        using System;
        using SafeSharp;

        static class Program
        {
            static int Main()
            {
                var bytes = new byte[2];
                using var listener = Listener.Open("127.0.0.1", 0, int.MaxValue, out var error);
                using var client = Connection.Open("127.0.0.1", listener == null ? 1 : listener.Port, int.MaxValue, out error);
                if (listener == null || client == null)
                {
                    return 1;
                }

                using var server = listener.Accept(out error);
                if (server == null)
                {
                    return 2;
                }

                Console.WriteLine($"{client.Write(in bytes, 0, 2, out error)} {(int)error} {server.Read(ref bytes, 0, 2, out error)} {(int)error}");
                Console.WriteLine($"{server.Write(in bytes, 0, 1, out error)} {(int)error} {client.Read(ref bytes, 0, 2, out error)} {(int)error}");
                return 0;
            }
        }
        """;

    /// <summary>Connects, finishes, and says what the errors were.</summary>
    private const string Errors = """
        using System;
        using SafeSharp;

        static class Program
        {
            static int Main()
            {
                using var listener = Listener.Open(0, 1000, out _);
                using var connection = Connection.Open("127.0.0.1", listener == null ? 1 : listener.Port, 5000, out var error);
                Console.Write($"{connection != null} {(int)error}");
                if (connection != null)
                {
                    Console.Write($", {connection.FinishWriting(out error)} {(int)error}");
                }

                return 0;
            }
        }
        """;

    /// <summary>
    /// Every error that Linux documents for the two calls, also those that need a network, from a library that is loaded before the one of
    /// the system.
    /// </summary>
    [Fact]
    public void Errors_of_linux_mean_the_same_as_on_dotnet()
    {
        HostTarget.RequireLinux("the errors are those of Linux");
        using var directory = new TempDirectory();
        string file = directory.Write("Program.cs", Errors);
        string assembly = directory.PathOf("program.dll");
        Assert.Equal("", ManagedOracle.Compile(file, assembly).AllOutput);
        string native = SafeSharpCli.Build(file, directory.PathOf("program"), 0);
        string library = LinuxRuntimeTests.Gcc(directory, ["-shared", "-fPIC", "-Wall", "-Werror", "-o", directory.PathOf("errors.so"), directory.Write("errors.c", """
            #define _GNU_SOURCE
            #include <dlfcn.h>
            #include <errno.h>
            #include <stdlib.h>
            #include <sys/socket.h>
            static int wanted(const char *name) { const char *value = getenv(name); return value != NULL ? atoi(value) : 0; }
            int connect(int socket, const struct sockaddr *address, socklen_t size)
            {
                int error = address->sa_family == AF_INET ? wanted("CONNECT_ERROR") : 0;
                if (error != 0) { errno = error; return -1; }
                return ((int (*)(int, const struct sockaddr *, socklen_t))dlsym(RTLD_NEXT, "connect"))(socket, address, size);
            }
            int shutdown(int socket, int how)
            {
                int error = wanted("SHUTDOWN_ERROR");
                if (error != 0) { errno = error; return -1; }
                return ((int (*)(int, int))dlsym(RTLD_NEXT, "shutdown"))(socket, how);
            }

            """)]);
        var expected = new Dictionary<int, string>
        {
            [1] = "False 2", [13] = "False 2", // EPERM, EACCES
            [98] = "False 3", // EADDRINUSE
            [110] = "False 4", // ETIMEDOUT
            [104] = "False 5", [103] = "False 5", // ECONNRESET, ECONNABORTED
            [111] = "False 7", // ECONNREFUSED
            [100] = "False 8", [101] = "False 8", [112] = "False 8", [113] = "False 8", // ENETDOWN, ENETUNREACH, EHOSTDOWN, EHOSTUNREACH
            [99] = "False 10", // EADDRNOTAVAIL
            [12] = "False 6", [22] = "False 6", [97] = "False 6", [105] = "False 6", // ENOMEM, EINVAL, EAFNOSUPPORT, ENOBUFS
        };
        foreach (var (code, text) in expected)
        {
            Assert.Equal((code, text, text), (code, Run("CONNECT_ERROR", code, ManagedOracle.DotNet, "exec", assembly), Run("CONNECT_ERROR", code, native)));
        }

        foreach (var (code, text) in new[] { (107, "True 0, True 0"), (32, "True 0, False 5"), (104, "True 0, False 5"), (105, "True 0, False 6") })
        {
            Assert.Equal((code, text, text), (code, Run("SHUTDOWN_ERROR", code, ManagedOracle.DotNet, "exec", assembly), Run("SHUTDOWN_ERROR", code, native)));
        }

        string Run(string variable, int code, string program, params string[] arguments)
        {
            var result = ProcessRunner.Run(program, arguments, NativeProgram.TimeLimit, directory.Root, environment =>
            {
                environment["LD_PRELOAD"] = library;
                environment[variable] = $"{code}";
            });
            return result.ExitCode == 0 ? result.StandardOutput : result.AllOutput;
        }
    }

    [Fact]
    public void Too_many_open_files_are_an_error_that_the_program_sees()
    {
        HostTarget.RequireLinux("the limit of open files is one of Linux");
        using var directory = new TempDirectory();
        string file = directory.Write("Program.cs", Exhaust);
        string assembly = directory.PathOf("program.dll");
        Assert.Equal("", ManagedOracle.Compile(file, assembly).AllOutput);
        Assert.Equal((0, "start\nTrue 6\nTrue 6\n6\n", ""), Run(ManagedOracle.DotNet, "exec", assembly));
        foreach (int level in new[] { 0, 3 })
        {
            Assert.Equal((0, "start\nTrue 6\nTrue 6\n6\n", ""), Run(SafeSharpCli.Build(file, directory.PathOf($"program{level}"), level)));
        }

        static (int?, string, string) Run(params string[] command)
        {
            var result = ProcessRunner.Run("/bin/sh", ["-c", "ulimit -n 250 && exec \"$0\" \"$@\"", .. command], NativeProgram.TimeLimit);
            return (result.ExitCode, result.StandardOutput, result.StandardError);
        }
    }

    [Fact]
    public void The_longest_time_limit_works()
    {
        using var directory = new TempDirectory();
        var result = DifferentialResult.Run(directory.Write("Program.cs", Patient));
        Assert.Equal("exit 0, output 'True 0 2 0\nTrue 0 1 0\n'", result.Managed.ReplaceLineEndings("\n"));
        Assert.Equal((result.Managed, result.Managed), (result.NativeO0, result.NativeO3));
    }

    /// <summary>
    /// What the calls of Windows can give while a program connects, see <see cref="FakeWinsock"/>. The fake says if a socket stays open.
    /// </summary>
    [Theory]
    [InlineData("", "True 0")]
    [InlineData("connect=0", "True 0")]
    [InlineData("connect=10051", "False 8")]
    [InlineData("connect=10065", "False 8")]
    [InlineData("connect=10049", "False 10")]
    [InlineData("connect=10013", "False 2")]
    [InlineData("connect=10055", "False 6")]
    [InlineData("pending=10061", "False 7")]
    [InlineData("pending=10050", "False 8")]
    [InlineData("pending=10064", "False 8")]
    [InlineData("pending=10049", "False 10")]
    [InlineData("pending=10060", "False 4")]
    [InlineData("pending=0", "False 6")] // Not writable, and no error either.
    [InlineData("select=10050", "False 8")]
    [InlineData("getsockopt=10050", "False 8")]
    [InlineData("nonblocking=10050", "False 8")]
    [InlineData("blocking=10050", "False 8")]
    [InlineData("option6.1=10050", "False 8")]
    [InlineData("option65535.4101=10050", "False 8")]
    [InlineData("option65535.4102=10050", "False 8")]
    [InlineData("socket=10050", "False 8")]
    [InlineData("start=10050", "False 8")]
    public void The_runtime_of_windows_handles_every_result_while_it_connects(string script, string expected)
    {
        HostTarget.RequireLinux("the module of Windows runs on Linux, with a fake of its sockets");
        using var server = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        server.Bind(new IPEndPoint(IPAddress.Loopback, 0));
        server.Listen();
        string input = $"{((IPEndPoint)server.LocalEndPoint!).Port}\n5000\n";
        foreach (int level in new[] { 0, 3 })
        {
            using var directory = new TempDirectory();
            var run = NativeProgram.Run(
                DialOfWindows.GetOrAdd(level, l => new(() => WindowsRuntimeOnLinuxTests.Build(Dial, l, FakeWinsock.Source))).Value,
                [], NativeProgram.TimeLimit, directory.Root, environment => environment["FAKE_SOCKETS"] = script, NativeProgram.ToBytes(input));
            Assert.Equal((0, expected, ""), (run.ExitCode, run.StandardOutput, run.StandardError));
        }
    }

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<int, Lazy<string>> DialOfWindows = new();

    /// <summary>What the client of <c>examples/v02</c> makes of answers that its own server never gives.</summary>
    [Fact]
    public void The_client_of_the_examples_reads_only_answers_that_mean_one_thing()
    {
        using var directory = new TempDirectory();
        string source = CopyClient(directory);
        string assembly = directory.PathOf("client.dll");
        Assert.True(ManagedOracle.Compile(source, assembly).Succeeded);
        string native = SafeSharpCli.Build(source, directory.PathOf(HostTarget.Executable("client")), 3);
        const string Wrong = "error: this is no answer of HTTP/1.1 that this program knows\n";
        foreach (var (answer, expected) in new[]
        {
            ("HTTP/1.1 200 OK\r\nContent-Length: 2\r\n\r\nok", "200 ok\n"),
            ("HTTP/1.1 200\r\ncontent-length:2\r\n\r\nok", "200 ok\n"),
            ("HTTP/1.1 200 OK\r\nContent-Length: \t 2 \t\r\n\r\nok", "200 ok\n"),
            ("HTTP/1.1 200 OK\r\nContent-Length: 2\r\nContent-Length: 2\r\n\r\nok", "200 ok\n"),
            ("HTTP/1.1 404 Not Found\r\nContent-Length: 0\r\n\r\n", "404 \n"),
            ("HTTP/1.1 2000 OK\r\nContent-Length: 2\r\n\r\nok", Wrong),
            ("HTTP/1.1 20 OK\r\nContent-Length: 2\r\n\r\nok", Wrong),
            ("HTTP/1.1 \r\n\r\n", Wrong),
            ("HTTP/1.1 200 OK\r\nTransfer-Encoding: chunked\r\nContent-Length: 2\r\n\r\nok", Wrong),
            ("HTTP/1.1 200 OK\r\nContent-Length: 2\r\ntransfer-encoding:chunked\r\n\r\nok", Wrong),
            ("HTTP/1.1 200 OK\r\nContent-Length: 2\r\nContent-Length: 1\r\n\r\nok", Wrong),
            ("HTTP/1.1 200 OK\r\nContent-Length: x\r\nContent-Length: 2\r\n\r\nok", Wrong),
            ("HTTP/1.1 200 OK\r\nContent-Length:\r\n\r\nok", Wrong),
            ("HTTP/1.1 200 OK\r\nContent-Length: 1048577\r\n\r\nok", Wrong),
            ("HTTP/1.1 200 OK\r\n\r\nok", Wrong),
            ("HTTP/1.1 200 OK\r\nContent-Length: 3\r\n\r\nok", "error: the server has ended the connection\n"),
        })
        {
            Assert.Equal((answer, expected, expected), (answer, Ask(answer, input => ManagedOracle.ExecuteInHost(assembly, input)), Ask(answer, input => NativeProgram.Execute(native, input))));
        }

        static string Ask(string answer, Func<string, ProcessResult> client)
        {
            using var server = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
            server.Bind(new IPEndPoint(IPAddress.Loopback, 0));
            server.Listen();
            var serving = new Thread(() =>
            {
                try
                {
                    using var connection = server.Accept();
                    connection.ReceiveTimeout = 60_000;
                    connection.Receive(new byte[4096]);
                    connection.Send(System.Text.Encoding.ASCII.GetBytes(answer));
                    connection.Shutdown(SocketShutdown.Send);
                    connection.Receive(new byte[4096]);
                }
                catch (SocketException)
                {
                    // The client has gone, or never came. The assertion shows what it said.
                }
            }) { IsBackground = true };
            serving.Start();
            string output = client($"127.0.0.1\n{((IPEndPoint)server.LocalEndPoint!).Port}\nGET /\n").StandardOutput.ReplaceLineEndings("\n");
            server.Dispose();
            serving.Join();
            return output;
        }
    }

    private static string CopyClient(TempDirectory directory)
    {
        string source = Directory.CreateDirectory(directory.PathOf("Client")).FullName;
        string examples = Path.Combine(AppContext.BaseDirectory, "examples", "v02");
        foreach (string file in Directory.GetFiles(Path.Combine(examples, "Client"), "*.cs").Append(Path.Combine(examples, "Api", "Utf8.cs")))
        {
            File.Copy(file, Path.Combine(source, Path.GetFileName(file)));
        }

        return source;
    }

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

    /// <summary>
    /// .NET for Linux ignores that a connection has already ended. What Windows says then is only known from this test, which writes it to its
    /// output: both targets must say the same.
    /// </summary>
    [Fact]
    public void Finishing_a_connection_that_has_ended_is_the_same_on_both_targets()
    {
        using var directory = new TempDirectory();
        var result = DifferentialResult.Run(directory.Write("Program.cs", Finish));
        TestContext.Current.TestOutputHelper?.WriteLine(result.Managed);
        Assert.StartsWith("exit 0, output 'read 0 5", result.Managed);
        if (!HostTarget.IsWindows)
        {
            Assert.Contains("read 0 5\nfinish True 0\nwrite False 5\nread 0 0\nread 0 0\nfinish True 0\nfinish again True 0\n", result.Managed);
        }

        Assert.Equal((result.Managed, result.Managed), (result.NativeO0, result.NativeO3));
    }

    /// <summary>The client of <c>examples/v02</c> and its server, each as a program of its own.</summary>
    [Fact]
    public void The_client_of_the_examples_talks_to_its_server()
    {
        using var directory = new TempDirectory();
        string server = SafeSharpCli.Build(ApiTests.CopySource(directory), directory.PathOf(HostTarget.Executable("api")), 3);
        string source = CopyClient(directory);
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
