using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;

namespace SafeSharp.Benchmarks;

/// <param name="Environment">Variables for the process, for example to choose the garbage collector.</param>
internal sealed record ApiServer(string Name, string Executable, string[] Arguments, params (string Name, string Value)[] Environment);

/// <summary>Compares servers with the API of examples/v02, see ADR-0035, section 8.</summary>
internal static class ApiBenchmark
{
    // Enough that a p99.9 is more than a few answers.
    private const int LeastAnswers = 100_000;
    private const int LoadThreads = 2;

    /// <summary>From this number on, all connections together, and then most of them idle.</summary>
    private const int Many = 64;

    /// <summary>With idle connections, so many make the load.</summary>
    private const int Active = 16;

    /// <summary>
    /// Whether the memory of a server grows: all requests in turn, from 4 connections, for so many minutes and at least 10 million
    /// requests.
    /// </summary>
    public static void RunLong(StringBuilder report, DirectoryInfo directory, string dotnet, ApiServer[] servers, double minutes)
    {
        const int Connections = 4;
        var (serverProcessors, clientProcessors) = Processors();
        var requests = Requests();
        report.Append("| Server | Requests | Minutes | Working set after a million | At the end | Largest |\n| --- | ---: | ---: | ---: | ---: | ---: |\n");
        foreach (var server in servers)
        {
            using var process = new Server(server, serverProcessors, Connections);
            Ask(process.Port, Request("PUT", "/items/7", requests[2].Body, close: true));
            var files = new List<(string Request, string Body)>();
            foreach (var (_, method, path, body) in requests)
            {
                string file = Path.Combine(directory.FullName, $"long{files.Count}");
                File.WriteAllBytes(file, Request(method, path, body));
                File.WriteAllBytes($"{file}.answer", Ask(process.Port, Request(method, path, body, close: true)));
                files.Add((file, $"{file}.answer"));
            }

            long started = Stopwatch.GetTimestamp();
            long total = 0;
            string? first = null;
            for (int round = 0; total < 10_000_000 || Stopwatch.GetElapsedTime(started).TotalMinutes < minutes; round++)
            {
                var (request, body) = files[round % files.Count];
                total += ApiLoad.Run(dotnet, clientProcessors, LoadThreads, process.Port, Connections, Connections, 10, 0, request, body).Latencies.Length;
                if (total >= 1_000_000)
                {
                    first ??= process.Memory().Split(" | ")[1];
                }
            }

            string[] end = process.Memory().Split(" | ");
            report.Append(CultureInfo.InvariantCulture, $"| {server.Name} | {total:N0} | {Stopwatch.GetElapsedTime(started).TotalMinutes:0} | {first} | {end[1]} | {end[0]} |\n");
            process.Stop();
        }
    }

    /// <param name="connections">How many connections to measure with. Every server gets as many threads for them.</param>
    public static void Run(StringBuilder report, DirectoryInfo directory, string dotnet, ApiServer[] servers, int[] connections, double seconds)
    {
        var (serverProcessors, clientProcessors) = Processors();
        report.Append(CultureInfo.InvariantCulture, $"""
            ### The API of `examples/v02`

            Client and server run on this computer, without a network. The servers have the logical processors {List(serverProcessors)}, the client {List(clientProcessors)}, on other cores. The client checks every answer. ASP.NET Core writes the same JSON with more spaces, so its answers are longer. Each server is a new process for each number of connections, and has as many threads as there are connections. With 64 connections and more, a second table has 16 that make the load, while each of the others sends a request every 2 seconds that does not count. Latencies are in milliseconds, from the time when a request should have been sent. The rates are half of what the slowest server and 70% of what the fastest one reached. 2 seconds without counting come before each measurement of at least {seconds} seconds.


            """);
        var requests = Requests();
        string record = requests[2].Body;
        byte[]? expectedItem = null;
        foreach (var (count, active) in connections.SelectMany(c => c < Many ? new[] { (c, c) } : [(c, c), (c, Active)]))
        {
            string label = $"{count} connection{(count == 1 ? "" : "s")}{(active == count ? "" : $", {active} of them active")}";
            var memory = new List<string>();
            foreach (var (name, method, path, body) in requests)
            {
                byte[]? expected = null;
                string requestFile = Path.Combine(directory.FullName, "request");
                File.WriteAllBytes(requestFile, Request(method, path, body));
                var running = new List<Server>();
                string BodyFile(Server server) => Path.Combine(directory.FullName, $"answer{running.IndexOf(server)}");
                try
                {
                    foreach (var server in servers)
                    {
                        var process = new Server(server, serverProcessors, count);
                        running.Add(process);
                        byte[] item = Ask(process.Port, Request("PUT", "/items/7", record, close: true));
                        Require(IsSame(expectedItem ??= item, item), $"{server.Name} formats an item in another way: {Encoding.UTF8.GetString(item)}");
                        byte[] answer = Ask(process.Port, Request(method, path, body, close: true));
                        expected ??= answer;
                        Require(IsSame(expected, answer), $"{server.Name} answers {name} in another way: {Encoding.UTF8.GetString(answer)}");
                        File.WriteAllBytes(BodyFile(process), answer);
                    }

                    LoadResult Load(Server server, double rate) => ApiLoad.Run(
                        dotnet, clientProcessors, LoadThreads, server.Port, count, active, rate == 0 ? seconds : Math.Max(seconds, LeastAnswers / rate), rate, requestFile, BodyFile(server));

                    var fastest = running.Select(s => Load(s, 0)).ToArray();
                    double[] rates = [Round(fastest.Min(r => r.Rate) * 0.5), Round(fastest.Max(r => r.Rate) * 0.7)];
                    report.Append(CultureInfo.InvariantCulture, $"#### {name}, {label}\n\n| Server | Most per second |{string.Concat(rates.Select(r => $" At {r:N0}: p50 | p95 | p99 | p99.9 | Maximum |"))}\n| --- | ---: |{string.Concat(rates.Select(_ => " ---: | ---: | ---: | ---: | ---: |"))}\n");
                    for (int i = 0; i < running.Count; i++)
                    {
                        report.Append(CultureInfo.InvariantCulture, $"| {servers[i].Name} | {fastest[i].Rate:N0} |");
                        foreach (double rate in rates)
                        {
                            // One that is nearly at its limit falls behind more and more, so its latencies say nothing.
                            var result = fastest[i].Rate < rate * 1.02 ? null : Load(running[i], rate);
                            report.Append(result == null || result.Rate < rate * 0.98
                                ? " too slow | | | | |"
                                : string.Concat(new[] { 50, 95, 99, 99.9, 100 }.Select(p => $" {Percentile(result.Latencies, p).ToString("0.000", CultureInfo.InvariantCulture)} |")));
                        }

                        report.Append('\n');
                        Console.WriteLine($"{name}, {label}, {servers[i].Name}: {fastest[i].Rate:N0} per second");
                        memory.Add($"| {name} | {servers[i].Name} | {running[i].FirstAnswer.ToString("0.0", CultureInfo.InvariantCulture)} ms | {running[i].Memory()} |\n");
                    }

                    report.Append('\n');
                    foreach (var server in running)
                    {
                        server.Stop();
                    }
                }
                finally
                {
                    foreach (var server in running)
                    {
                        server.Dispose();
                    }
                }
            }

            report.Append(CultureInfo.InvariantCulture, $"#### Start and memory, {label}\n\nThe time from creating the process to the first answer, once, and the memory of the process after all loads above.\n\n| Request | Server | First answer | Largest working set | Working set at the end |\n| --- | --- | ---: | ---: | ---: |\n{string.Concat(memory)}\n");
        }
    }

    private static (string Name, string Method, string Path, string Body)[] Requests()
    {
        string record = """{"id":17,"name":"Person 4711","active":true,"score":4711.25,"tags":["a1","été",null],"address":{"street":"Road 17","points":[17,42]}}""";
        string records = $"[{string.Join(",", Enumerable.Repeat(record, 75))}]";
        return
        [
            ("GET /health", "GET", "/health", ""),
            ("GET /items/7", "GET", "/items/7", ""),
            ("PUT /items/8", "PUT", "/items/8", record),
            ($"POST /format, {Encoding.UTF8.GetByteCount(records) / 1024.0:0} KB", "POST", "/format", records),
        ];
    }

    /// <summary>The same bytes, or the same JSON: ASP.NET Core writes each element of an array on its own line.</summary>
    private static bool IsSame(byte[] expected, byte[] actual) => actual.AsSpan().SequenceEqual(expected)
        || (expected[0] is (byte)'{' or (byte)'[' && JsonElement.DeepEquals(JsonElement.Parse(expected), JsonElement.Parse(actual)));

    private static double Round(double rate) => rate < 1_000 ? Math.Floor(rate) : Math.Floor(rate / 100) * 100;

    private static double Percentile(double[] sorted, double percent) => sorted[(int)Math.Ceiling(sorted.Length * percent / 100.0) - 1];

    private static void Require(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }

    /// <summary>Halves the cores, so that no core has logical processors of both. Windows numbers those of one core one after the other.</summary>
    private static (long Server, long Client) Processors()
    {
        int count = Math.Min(Environment.ProcessorCount, 62);
        Require(count >= 4, "the benchmarks need 4 logical processors");
        var cores = Enumerable.Range(0, count)
            .GroupBy(i => OperatingSystem.IsLinux() ? File.ReadAllText($"/sys/devices/system/cpu/cpu{i}/topology/thread_siblings_list") : $"{i / 2}")
            .Select(g => g.Sum(i => 1L << i))
            .ToArray();
        Require(cores.Length >= 2, "the benchmarks need 2 cores");
        return (cores.Take(cores.Length / 2).Sum(), cores.Skip(cores.Length / 2).Sum());
    }

    private static string List(long processors) => string.Join(", ", Enumerable.Range(0, 63).Where(i => (processors >> i & 1) != 0));

    private static byte[] Request(string method, string path, string body, bool close = false) => Encoding.UTF8.GetBytes(
        $"{method} {path} HTTP/1.1\r\nHost: localhost\r\n{(close ? "Connection: close\r\n" : "")}{(body == "" ? "" : $"Content-Type: application/json\r\nContent-Length: {Encoding.UTF8.GetByteCount(body)}\r\n")}\r\n{body}");

    /// <summary>Gives the body of the answer. The connection ends after it.</summary>
    private static byte[] Ask(int port, byte[] request)
    {
        using var client = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp) { ReceiveTimeout = 20_000 };
        client.Connect(IPAddress.Loopback, port);
        client.Send(request);
        var all = new MemoryStream();
        byte[] buffer = new byte[65_536];
        for (int size = client.Receive(buffer); size > 0; size = client.Receive(buffer))
        {
            all.Write(buffer, 0, size);
        }

        byte[] answer = all.ToArray();
        int head = answer.AsSpan().IndexOf("\r\n\r\n"u8);
        Require(answer.AsSpan().StartsWith("HTTP/1.1 200 OK\r\n"u8) && head > 0, $"a wrong answer: {Encoding.UTF8.GetString(answer)}");
        return answer[(head + 4)..];
    }

    private sealed class Server : IDisposable
    {
        private readonly Process _process;

        public Server(ApiServer server, long processors, int threads)
        {
            var start = new ProcessStartInfo(server.Executable, server.Arguments) { RedirectStandardInput = true, RedirectStandardOutput = true, UseShellExecute = false };
            foreach (var (name, value) in server.Environment)
            {
                start.Environment[name] = value;
            }

            // A process starts with the processors of the one that creates it.
            using var self = Process.GetCurrentProcess();
            nint before = 0;
            if (OperatingSystem.IsWindows() || OperatingSystem.IsLinux())
            {
                before = self.ProcessorAffinity;
                self.ProcessorAffinity = (nint)processors;
            }

            long started = Stopwatch.GetTimestamp();
            try
            {
                _process = Process.Start(start)!;
            }
            finally
            {
                if (OperatingSystem.IsWindows() || OperatingSystem.IsLinux())
                {
                    self.ProcessorAffinity = before;
                }
            }

            _process.StandardInput.Write($"0\n{threads}\n");
            _process.StandardInput.Close();
            string line = _process.StandardOutput.ReadLine() ?? "nothing";
            Require(line.StartsWith("listening on 127.0.0.1:", StringComparison.Ordinal), $"{server.Name} did not start: {line}");
            Port = int.Parse(line.AsSpan(line.LastIndexOf(':') + 1), CultureInfo.InvariantCulture);
            Ask(Port, Request("GET", "/health", "", close: true));
            FirstAnswer = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
        }

        public int Port { get; }

        public double FirstAnswer { get; }

        public string Memory()
        {
            _process.Refresh();
            return $"{_process.PeakWorkingSet64 / 1024:N0} KB | {_process.WorkingSet64 / 1024:N0} KB";
        }

        public void Stop()
        {
            Ask(Port, Request("POST", "/stop", "", close: true));
            Require(_process.WaitForExit(30_000) && _process.ExitCode == 0, "a server did not end as it should");
        }

        public void Dispose()
        {
            if (!_process.HasExited)
            {
                _process.Kill(entireProcessTree: true);
            }

            _process.Dispose();
        }
    }
}
