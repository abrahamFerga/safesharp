using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Sockets;

namespace SafeSharp.Benchmarks;

/// <summary>What a load did. Latencies are in milliseconds and sorted.</summary>
internal sealed record LoadResult(double Seconds, double[] Latencies)
{
    public double Rate => Latencies.Length / Seconds;
}

/// <summary>
/// The client of the API benchmarks, a process of its own. It sends the same request again and again, and checks each answer. It never
/// sleeps, so that it adds no delay of its own.
/// </summary>
internal static class ApiLoad
{
    private const double WarmupSeconds = 2;

    /// <summary>An idle connection sends a request from time to time, before the servers close it after 5 seconds.</summary>
    private const double IdleSeconds = 2;

    /// <summary>Asks for a load in a new process on the given processors.</summary>
    /// <param name="active">So many of the connections make the load. The others are idle, and their requests do not count.</param>
    /// <param name="rate">Requests per second of all active connections together, or 0 for as many as possible.</param>
    public static LoadResult Run(string dotnet, long processors, int threads, int port, int connections, int active, double seconds, double rate, string request, string body)
    {
        var start = new ProcessStartInfo(
            dotnet,
            [
                "exec", typeof(ApiLoad).Assembly.Location, "api-load", $"{processors}", $"{threads}", $"{port}", $"{connections}", $"{active}",
                seconds.ToString(CultureInfo.InvariantCulture), rate.ToString(CultureInfo.InvariantCulture), request, body,
            ])
        { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
        using var process = Process.Start(start)!;
        var error = process.StandardError.ReadToEndAsync();
        string output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException($"the client failed: {error.Result}");
        }

        string[] lines = output.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        return new LoadResult(
            double.Parse(lines[0], CultureInfo.InvariantCulture),
            [.. lines.Skip(1).Select(l => double.Parse(l, CultureInfo.InvariantCulture)).Order()]);
    }

    /// <param name="args">See <see cref="Run"/>. The request and the body of its answer are files.</param>
    public static int Send(string[] args)
    {
        if (OperatingSystem.IsWindows() || OperatingSystem.IsLinux())
        {
            Process.GetCurrentProcess().ProcessorAffinity = (nint)long.Parse(args[0], CultureInfo.InvariantCulture);
        }

        int threads = int.Parse(args[1], CultureInfo.InvariantCulture);
        int port = int.Parse(args[2], CultureInfo.InvariantCulture);
        int connections = int.Parse(args[3], CultureInfo.InvariantCulture);
        int active = int.Parse(args[4], CultureInfo.InvariantCulture);
        double seconds = double.Parse(args[5], CultureInfo.InvariantCulture);
        double rate = double.Parse(args[6], CultureInfo.InvariantCulture);
        byte[] request = File.ReadAllBytes(args[7]);
        byte[] body = File.ReadAllBytes(args[8]);

        var all = new Connection[connections];
        for (int i = 0; i < connections; i++)
        {
            all[i] = new Connection(port, request, body);
        }

        long begin = Stopwatch.GetTimestamp();
        long counted = begin + (long)(WarmupSeconds * Stopwatch.Frequency);
        long end = counted + (long)(seconds * Stopwatch.Frequency);
        double interval = rate == 0 ? 0 : Stopwatch.Frequency * active / rate;
        Exception? failure = null;
        var workers = new Thread[Math.Min(threads, active)];
        for (int w = 0; w < workers.Length; w++)
        {
            Connection[] own = [.. all.Take(active).Where((_, i) => i % workers.Length == w)];
            Connection[] idle = [.. all.Skip(active).Where((_, i) => i % workers.Length == w)];
            for (int i = 0; i < own.Length; i++)
            {
                own[i].Schedule(begin, interval, (double)i / own.Length);
            }

            for (int i = 0; i < idle.Length; i++)
            {
                idle[i].Schedule(begin, IdleSeconds * Stopwatch.Frequency, (double)i / idle.Length);
            }

            workers[w] = new Thread(() =>
            {
                try
                {
                    Work([.. own, .. idle], counted, end);
                }
                catch (Exception exception)
                {
                    failure = exception;
                }
            });
            workers[w].Start();
        }

        foreach (var worker in workers)
        {
            worker.Join();
        }

        if (failure != null)
        {
            Console.Error.WriteLine(failure);
            return 1;
        }

        using var output = new StreamWriter(Console.OpenStandardOutput());
        output.WriteLine(seconds.ToString(CultureInfo.InvariantCulture));
        foreach (long latency in all.Take(active).SelectMany(c => c.Latencies))
        {
            output.WriteLine((latency * 1_000.0 / Stopwatch.Frequency).ToString("0.####", CultureInfo.InvariantCulture));
        }

        return 0;
    }

    private static void Work(Connection[] connections, long counted, long end)
    {
        // To ask each of many connections costs more than to ask the system once which ones have something.
        const int Few = 16;
        var waiting = new List<Socket>();
        var ready = new HashSet<Socket>();
        while (Stopwatch.GetTimestamp() < end)
        {
            if (connections.Length > Few)
            {
                waiting.Clear();
                ready.Clear();
                waiting.AddRange(connections.Where(c => c.IsWaiting).Select(c => c.Socket));
                if (waiting.Count > 0)
                {
                    Socket.Select(waiting, null, null, 0);
                    ready.UnionWith(waiting);
                }
            }

            foreach (var connection in connections)
            {
                if (!connection.IsWaiting)
                {
                    connection.SendIfDue();
                }
                else if (connections.Length <= Few || ready.Contains(connection.Socket))
                {
                    connection.Receive(counted, end);
                }
            }
        }
    }

    private sealed class Connection
    {
        private readonly byte[] _request;
        private readonly byte[] _body;
        private readonly byte[] _buffer;
        private double _due;
        private double _interval;
        private long _started;
        private int _received;
        private int _size;

        public Connection(int port, byte[] request, byte[] body)
        {
            _request = request;
            _body = body;
            _buffer = new byte[body.Length + 4_096];
            Socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
            Socket.Connect(IPAddress.Loopback, port);
            Socket.Blocking = false;
        }

        public Socket Socket { get; }

        public List<long> Latencies { get; } = [];

        public bool IsWaiting { get; private set; }

        public void Schedule(long begin, double interval, double share)
        {
            _interval = interval;
            _due = begin + interval * share;
        }

        public void SendIfDue()
        {
            long now = Stopwatch.GetTimestamp();
            if (_interval > 0)
            {
                if (now < _due)
                {
                    return;
                }

                // Counts from the time when it should have been sent, so slow answers are not hidden.
                _started = (long)_due;
                _due += _interval;
            }
            else
            {
                _started = now;
            }

            int sent = 0;
            while (sent < _request.Length)
            {
                int size = Socket.Send(_request, sent, _request.Length - sent, SocketFlags.None, out var error);
                sent += error is SocketError.Success ? size : error is SocketError.WouldBlock ? 0 : throw new SocketException((int)error);
            }

            _received = 0;
            IsWaiting = true;
        }

        public void Receive(long counted, long end)
        {
            int size = Socket.Receive(_buffer, _received, _buffer.Length - _received, SocketFlags.None, out var error);
            if (error is SocketError.WouldBlock)
            {
                return;
            }

            if (error is not SocketError.Success || size == 0)
            {
                throw new InvalidOperationException($"the server ended the connection: {error}");
            }

            _received += size;
            if (_size == 0)
            {
                // All answers to one request have the same size.
                int head = _buffer.AsSpan(0, _received).IndexOf("\r\n\r\n"u8);
                if (head < 0)
                {
                    return;
                }

                _size = head + 4 + _body.Length;
            }

            if (_received < _size)
            {
                return;
            }

            var answer = _buffer.AsSpan(0, _received);
            if (_received != _size || !answer.StartsWith("HTTP/1.1 200 OK\r\n"u8) || !answer.EndsWith(_body))
            {
                throw new InvalidOperationException($"a wrong answer: {System.Text.Encoding.UTF8.GetString(answer)}");
            }

            long now = Stopwatch.GetTimestamp();
            if (now >= counted && now < end)
            {
                Latencies.Add(now - _started);
            }

            IsWaiting = false;
        }
    }
}
