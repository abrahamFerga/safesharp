using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using SafeSharp.Backend.LLVM;

namespace SafeSharp.IntegrationTests;

/// <summary>Sockets, as specified in ADR-0037: the same client sees and causes the same with .NET and with native programs.</summary>
public class SocketTests
{
    /// <summary>The first byte of a connection says what the program does with it. It writes what happened to its output.</summary>
    private const string Program = """
        using System;
        using SafeSharp;

        static class Program
        {
            const int Size = 65536;

            // Reads until the other side ends, and gives the bytes back if the client wants them.
            static bool Echo(in Connection connection, bool givesBack)
            {
                var buffer = new byte[Size];
                int total = 0;
                uint sum = 0;
                int received = connection.Read(ref buffer, 0, Size, out var error);
                while (received > 0)
                {
                    total += received;
                    for (int i = 0; i < received; i++)
                    {
                        sum = sum * 31 + buffer[i];
                    }

                    if (givesBack && !connection.Write(in buffer, 0, received, out error))
                    {
                        break;
                    }

                    received = connection.Read(ref buffer, 0, Size, out error);
                }

                Console.WriteLine($"  read {total}, sum {sum}, error {(int)error}");
                return true;
            }

            // Writes until it fails.
            static void Flood(in Connection connection)
            {
                var buffer = new byte[Size];
                IoError error;
                while (connection.Write(in buffer, 0, Size, out error))
                {
                }

                Console.WriteLine($"  write failed: {(int)error}, again: {connection.Write(in buffer, 0, 0, out error)} {(int)error}");
            }

            static bool Serve(in Connection connection)
            {
                var first = new byte[3];
                int size = connection.Read(ref first, 1, 1, out var error);
                if (size == 0)
                {
                    Console.WriteLine($"  nothing, error {(int)error}");
                    return true;
                }

                Console.WriteLine($"{(char)first[1]} {first[0]} {first[2]}");
                switch (first[1])
                {
                    case (byte)'e':
                        return Echo(in connection, true);
                    case (byte)'r':
                        return Echo(in connection, false);
                    case (byte)'w':
                        Flood(in connection);
                        return true;
                    case (byte)'b':
                        var big = new byte[20000000];
                        Console.WriteLine($"  wrote all: {connection.Write(in big, 0, big.Length, out error)} {(int)error}");
                        return true;
                    case (byte)'c':
                        return true; // Closes at once.
                    default:
                        return false;
                }
            }

            static int Main()
            {
                int port;
                using (var listener = Listener.Open(0, 1500, out _))
                {
                    if (listener == null)
                    {
                        return 1;
                    }

                    port = listener.Port;
                    using var second = Listener.Open(port, 1500, out var inUse);
                    Console.WriteLine($"second: {second == null} {(int)inUse}");
                    using var none = listener.Accept(out var timedOut);
                    Console.WriteLine($"no client: {none == null} {(int)timedOut}");
                    Console.WriteLine($"port {port}");
                    bool isOpen = true;
                    while (isOpen)
                    {
                        using var connection = listener.Accept(out var error);
                        if (connection != null)
                        {
                            isOpen = Serve(in connection);
                        }
                        else if (error != IoError.TimedOut)
                        {
                            Console.WriteLine($"accept: {(int)error}");
                            return 2;
                        }
                    }
                }

                using var again = Listener.Open(port, 1, out var reopened);
                Console.WriteLine($"again: {again != null && again.Port == port} {(int)reopened}");
                return 0;
            }
        }
        """;

    [Fact]
    public void A_server_behaves_as_on_dotnet()
    {
        using var directory = new TempDirectory();
        string file = directory.Write("Program.cs", Program);
        string assembly = directory.PathOf("program.dll");
        Assert.Equal("", ManagedOracle.Compile(file, assembly).AllOutput);

        // What .NET reports for 20 MB that nobody reads. Linux takes a part of them, Windows takes them all at once.
        string isWritten = OperatingSystem.IsWindows() ? "True 0" : "False 4";
        string expected = $"""
            second: True 3
            no client: True 4
            port
            e 0 0
              read 5, sum 99162322, error 0
            r 0 0
              read 0, sum 0, error 0
            r 0 0
              read 0, sum 0, error 4
            r 0 0
              read 50, sum 1900589081, error 0
            r 0 0
              read 0, sum 0, error 5
              nothing, error 0
              nothing, error 4
            w 0 0
              write failed: 4, again: True 0
            w 0 0
              write failed: 5, again: True 0
            b 0 0
              wrote all: {isWritten}
            c 0 0
            e 0 0
              read 5000000, sum 4069826648, error 0
            q 0 0
            again: True 0

            """;
        Assert.Equal(expected, Run(ManagedOracle.DotNet, Talk, "exec", assembly));
        foreach (int level in new[] { 0, 3 })
        {
            Assert.Equal(expected, Run(SafeSharpCli.Build(file, directory.PathOf(HostTarget.Executable($"program{level}")), level), Talk));
        }
    }

    /// <summary>
    /// One <c>write</c> of Linux takes at most 0x7ffff000 bytes. That is no expired time limit. The array is never written to, so it
    /// takes no memory. Windows has no such limit, and there one call would have to keep all of it.
    /// </summary>
    [Fact]
    public void More_than_one_write_of_linux_takes_is_sent()
    {
        if (OperatingSystem.IsWindows())
        {
            Assert.Skip("a limit of Linux");
        }

        using var directory = new TempDirectory();
        string file = directory.Write("Program.cs", """
            using System;
            using SafeSharp;

            static class Program
            {
                static int Main()
                {
                    using var listener = Listener.Open(0, 60000, out _);
                    if (listener == null)
                    {
                        return 1;
                    }

                    Console.WriteLine($"port {listener.Port}");
                    using var connection = listener.Accept(out _);
                    if (connection == null)
                    {
                        return 2;
                    }

                    var bytes = new byte[2147479553];
                    Console.WriteLine($"{connection.Write(in bytes, 0, bytes.Length, out var error)} {(int)error}");
                    return 0;
                }
            }
            """);
        string assembly = directory.PathOf("program.dll");
        Assert.Equal("", ManagedOracle.Compile(file, assembly).AllOutput);
        Assert.Equal("port\nTrue 0\n", Run(ManagedOracle.DotNet, ReceiveAll, "exec", assembly));
        Assert.Equal("port\nTrue 0\n", Run(SafeSharpCli.Build(file, directory.PathOf("program"), 3), ReceiveAll));

        static void ReceiveAll(int port)
        {
            using var client = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
            client.Connect(IPAddress.Loopback, port);
            byte[] buffer = new byte[1 << 20];
            long total = 0;
            int received = client.Receive(buffer);
            while (received > 0)
            {
                total += received;
                received = client.Receive(buffer);
            }

            Assert.Equal(2147479553, total);
        }
    }

    [Theory]
    [InlineData(-1, 1000)]
    [InlineData(65_536, 1000)]
    [InlineData(0, 0)]
    [InlineData(0, -1)]
    public void Numbers_outside_of_their_range_end_the_program(int port, int timeout)
    {
        using var directory = new TempDirectory();
        string file = directory.Write("Program.cs", $$"""
            using SafeSharp;

            static class Program
            {
                static int Main()
                {
                    using var listener = Listener.Open({{port}}, {{timeout}}, out _);
                    return 1;
                }
            }
            """);
        string assembly = directory.PathOf("program.dll");
        Assert.Equal("", ManagedOracle.Compile(file, assembly).AllOutput);
        Assert.Equal("System.ArgumentOutOfRangeException", ManagedOracle.ExecuteInHost(assembly).StandardError);
        var actual = NativeProgram.Execute(SafeSharpCli.Build(file, directory.PathOf(HostTarget.Executable("program")), 3));
        Assert.Equal((134, "argument out of range"), (actual.ExitCode, actual.StandardError.Trim().Split(": ")[^1]));
    }

    private static string Run(string program, Action<int> talk, params string[] arguments)
    {
        var start = new ProcessStartInfo(program, arguments) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
        using var process = Process.Start(start)!;
        using var watchdog = new Timer(_ => process.Kill(entireProcessTree: true), null, NativeProgram.TimeLimit, Timeout.InfiniteTimeSpan);
        var error = process.StandardError.ReadToEndAsync();
        var lines = new List<string>();
        string? line = process.StandardOutput.ReadLine();
        while (line is not null && !line.StartsWith("port ", StringComparison.Ordinal))
        {
            lines.Add(line);
            line = process.StandardOutput.ReadLine();
        }

        Assert.NotNull(line);
        talk(int.Parse(line["port ".Length..], System.Globalization.CultureInfo.InvariantCulture));
        string rest = process.StandardOutput.ReadToEnd().ReplaceLineEndings("\n");
        process.WaitForExit();
        Assert.Equal((0, ""), (process.ExitCode, error.Result));
        return string.Concat(lines.Select(l => l + "\n")) + "port\n" + rest;
    }

    /// <summary>
    /// One connection after the other. The server only accepts the next one when it is done. It gives up after 1.5 seconds: with
    /// 0.3, a busy runner of CI once stopped this side for longer than that (51590033510).
    /// </summary>
    private static void Talk(int port)
    {
        using (var client = Connect())
        {
            client.Send("ehello"u8);
            client.Shutdown(SocketShutdown.Send);
            Assert.Equal("hello"u8.ToArray(), ReadAll(client));
        }

        using (var client = Connect("r")) // Ends at once.
        {
        }

        using (var client = Connect("r")) // Silent.
        {
            Assert.Empty(ReadAll(client)); // Until the server gives up.
        }

        using (var client = Connect("r"))
        {
            for (int i = 0; i < 50; i++)
            {
                client.Send([(byte)i]);
                Thread.Sleep(2);
            }
        }

        using (var client = Connect("r"))
        {
            Thread.Sleep(50);
            client.LingerState = new LingerOption(true, 0); // Closing resets the connection.
        }

        Connect().Dispose();
        using (var client = Connect())
        {
            Assert.Empty(ReadAll(client));
        }

        using (var client = Connect("w")) // Does not read.
        {
            Thread.Sleep(5000);
        }

        using (var client = Connect("w"))
        {
            client.Receive(new byte[1000]);
        }

        // The limit is one for the whole write, also if the system took a part of the bytes at first.
        using (var client = Connect("b"))
        {
            Thread.Sleep(2500);
        }

        using (var client = Connect("c"))
        {
            Assert.Empty(ReadAll(client));
        }

        using (var client = Connect("e"))
        {
            var sent = new byte[5_000_000];
            for (int i = 0; i < sent.Length; i++)
            {
                sent[i] = (byte)(i * 7 % 251);
            }

            // Not from the thread pool, which other tests can keep busy for longer than the server waits.
            Exception? failure = null;
            var sending = new Thread(() =>
            {
                try
                {
                    client.Send(sent);
                    client.Shutdown(SocketShutdown.Send);
                }
                catch (SocketException e)
                {
                    failure = e;
                }
            });
            sending.Start();
            byte[] received = ReadAll(client);
            sending.Join();
            Assert.True(received.AsSpan().SequenceEqual(sent), $"{received.Length} of {sent.Length} bytes came back; sending: {failure?.Message ?? "all sent"}");
        }

        Connect("q").Dispose();

        Socket Connect(string first = "")
        {
            var client = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp) { ReceiveTimeout = 20_000, SendTimeout = 20_000 };
            client.Connect(IPAddress.Loopback, port);
            client.Send(System.Text.Encoding.ASCII.GetBytes(first));
            return client;
        }
    }

    private static byte[] ReadAll(Socket client)
    {
        var all = new MemoryStream();
        var buffer = new byte[65_536];
        for (int size = client.Receive(buffer); size > 0; size = client.Receive(buffer))
        {
            all.Write(buffer, 0, size);
        }

        return all.ToArray();
    }
}
