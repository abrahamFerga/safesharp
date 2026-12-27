using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace SafeSharp.IntegrationTests;

/// <summary>The goal after v0.1: the API of <c>examples/v02</c>, see ADR-0035.</summary>
public class ApiTests
{
    private const string BadRequest = "Bad Request\n";

    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    public void Every_request_gets_the_expected_answer_on_dotnet(int threads)
    {
        using var directory = new TempDirectory();
        string assembly = directory.PathOf("api.dll");
        var compilation = ManagedOracle.Compile(CopySource(directory), assembly);
        Assert.True(compilation.Succeeded, compilation.AllOutput);
        Check(threads, ManagedOracle.DotNet, "exec", assembly);
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(1, 3)]
    [InlineData(4, 0)]
    [InlineData(4, 3)]
    public void Every_request_gets_the_expected_answer_natively(int threads, int level)
    {
        using var directory = new TempDirectory();
        Check(threads, SafeSharpCli.Build(CopySource(directory), directory.PathOf(HostTarget.Executable("api")), level));
    }

    /// <summary>The files of the API and those of the JSON tool that it uses, as its project lists them.</summary>
    internal static string CopySource(TempDirectory directory)
    {
        string examples = Path.Combine(AppContext.BaseDirectory, "examples");
        string source = Directory.CreateDirectory(directory.PathOf("Api")).FullName;
        foreach (string file in Directory.GetFiles(Path.Combine(examples, "v01", "JsonFormat"), "*.cs").Where(f => Path.GetFileName(f) is not ("Input.cs" or "Program.cs"))
            .Concat(Directory.GetFiles(Path.Combine(examples, "v02", "Api"), "*.cs")))
        {
            File.Copy(file, Path.Combine(source, Path.GetFileName(file)));
        }

        return source;
    }

    /// <summary>Starts the server, sends every request, and stops it.</summary>
    internal static void Check(int threads, string program, params string[] arguments)
    {
        using var server = new Server(threads, program, arguments);
        var differences = new StringBuilder();
        foreach (var (name, parts, answers) in Requests())
        {
            string actual = server.Send(parts);
            string expected = string.Concat(answers.Select(a => a.Text));
            if (actual != expected)
            {
                differences.Append($"{name}:\n{Shorten(actual)}\ninstead of\n{Shorten(expected)}\n");
            }
        }

        // Several clients at once.
        Parallel.For(0, 4, client =>
        {
            for (int i = 0; i < 20; i++)
            {
                string value = $"[{client}, {i}]";
                string actual = server.Send(Request("PUT", $"/items/{100 + client}", value, close: false) + Request("GET", $"/items/{100 + client}"));
                string expected = new Answer(200, value + "\n", IsOpen: true).Text + new Answer(200, value + "\n").Text;
                if (actual != expected)
                {
                    lock (differences)
                    {
                        differences.Append($"client {client}, {i}:\n{Shorten(actual)}\n");
                    }
                }
            }
        });

        Assert.Equal("", differences.ToString());
        Assert.Equal(new Answer(200, "stopping\n").Text, server.Send(Request("POST", "/stop")));
        Assert.Equal((0, ""), server.WaitForEnd());
    }

    private static string Shorten(string text) => text.Length < 600 ? text : $"{text[..500]}... ({text.Length} characters)";

    private readonly record struct Answer(int Status, string Body, bool IsOpen = false)
    {
        public string Text => $"HTTP/1.1 {Status} {Reason}\r\nContent-Type: text/plain; charset=utf-8\r\nContent-Length: {Encoding.UTF8.GetByteCount(Body)}\r\n"
            + (IsOpen ? "" : "Connection: close\r\n") + $"\r\n{Body}";

        private string Reason => Status switch
        {
            200 => "OK",
            400 => "Bad Request",
            404 => "Not Found",
            405 => "Method Not Allowed",
            413 => "Content Too Large",
            431 => "Request Header Fields Too Large",
            501 => "Not Implemented",
            505 => "HTTP Version Not Supported",
            _ => throw new InvalidOperationException($"No test expects {Status}."),
        };
    }

    private static string Request(string method, string path, string body = "", bool close = true, string headers = "", string version = "HTTP/1.1") =>
        $"{method} {path} {version}\r\nHost: 127.0.0.1\r\n{headers}{(body.Length > 0 ? $"Content-Length: {Encoding.UTF8.GetByteCount(body)}\r\n" : "")}{(close ? "Connection: close\r\n" : "")}\r\n{body}";

    private static IEnumerable<(string Name, byte[][] Parts, Answer[] Answers)> Requests()
    {
        const string nested = "{\"a\":[1,2,{\"b\":\"ü😀\"}]}";
        // The formatter ends its lines as the system does, and the answer has one more line end.
        string formatted = "{\n  \"a\": [\n    1,\n    2,\n    {\n      \"b\": \"ü😀\"\n    }\n  ]\n}".ReplaceLineEndings() + "\n";
        yield return Case("health", Request("GET", "/health"), new Answer(200, "ok\n"));
        yield return Case("health with POST", Request("POST", "/health"), new Answer(405, "Method Not Allowed\n"));
        yield return Case("unknown path", Request("GET", "/"), new Answer(404, "Not Found\n"));
        yield return Case("format", Request("POST", "/format", nested), new Answer(200, formatted));
        yield return ("format, one byte at a time", [.. Encoding.UTF8.GetBytes(Request("POST", "/format", nested)).Select(b => new[] { b })], [new Answer(200, formatted)]);
        yield return Case("format of an incomplete text", Request("POST", "/format", "{\"a\":"), new Answer(400, "line 1, column 6: the input ends too early\n"));
        yield return Case(
            "format, all kinds of line ends",
            Request("POST", "/format", "[1,\r\n2,\n\r 3x]"),
            new Answer(400, "line 4, column 3: only true, false and null can be written without quotes\n"));
        yield return Case("format without a body", Request("POST", "/format"), new Answer(400, "line 1, column 1: the input ends too early\n"));
        foreach (byte[] wrong in new byte[][] { [0xFF], [0xC0, 0x80], [0xED, 0xA0, 0x80], [0xF4, 0x90, 0x80, 0x80], [0xE2, 0x82], [0x80] })
        {
            byte[] head = Encoding.ASCII.GetBytes($"POST /format HTTP/1.1\r\nConnection: close\r\nContent-Length: {wrong.Length + 2}\r\n\r\n\"");
            yield return ($"invalid UTF-8 {Convert.ToHexString(wrong)}", [[.. head, .. wrong, (byte)'"']], [new Answer(400, BadRequest)]);
        }

        yield return Case("get before put", Request("GET", "/items/7"), new Answer(404, "Not Found\n"));
        yield return Case(
            "put and get on one connection",
            Request("PUT", "/items/7", "[1,2]", close: false) + Request("GET", "/items/7"),
            new Answer(200, "[1, 2]\n", IsOpen: true),
            new Answer(200, "[1, 2]\n"));
        yield return Case("put of an invalid value", Request("PUT", "/items/7", "[1"), new Answer(400, "line 1, column 3: the input ends too early\n"));
        yield return Case("put of a large value", Request("PUT", "/items/7", $"\"{new string('a', 1100)}\""), new Answer(413, "Content Too Large\n"));
        yield return Case("get after a failed put", Request("GET", "/items/007"), new Answer(200, "[1, 2]\n"));
        yield return Case("put behind the last item", Request("PUT", "/items/1000", "1"), new Answer(404, "Not Found\n"));
        yield return Case("item with DELETE", Request("DELETE", "/items/7"), new Answer(405, "Method Not Allowed\n"));
        foreach (string path in new[] { "/items/", "/items/1x", "/items/-1", "/items/1234567", "/item", "/items" })
        {
            yield return Case(path, Request("GET", path), new Answer(404, "Not Found\n"));
        }

        yield return Case("HTTP/1.0", Request("GET", "/health", close: false, version: "HTTP/1.0"), new Answer(200, "ok\n"));
        yield return Case("HTTP/2.0", Request("GET", "/health", version: "HTTP/2.0"), new Answer(505, "HTTP Version Not Supported\n"));
        foreach (string line in new[] { "", "GET", "GET /health", "GET  /health HTTP/1.1", " /health HTTP/1.1", "GET health HTTP/1.1", "GET /health FTP/1.1", "GET /health HTTP/1.1 ", "GET /h\u00e4 HTTP/1.1" })
        {
            yield return Case($"request line '{line}'", $"{line}\r\n\r\n", new Answer(400, BadRequest));
        }

        foreach (string header in new[] { "no colon", ": x", "a b: x", "Content-Length: -1", "Content-Length: 1x", "Content-Length:", "Content-Length: 1\r\nContent-Length: 2" })
        {
            yield return Case($"header '{header}'", Request("POST", "/format", headers: $"{header}\r\n"), new Answer(400, BadRequest));
        }

        yield return Case("chunked body", Request("POST", "/format", headers: "transfer-ENCODING: chunked\r\n"), new Answer(501, "Not Implemented\n"));
        yield return Case("too large body", Request("POST", "/format", headers: "Content-Length: 99999999999\r\n"), new Answer(413, "Content Too Large\n"));
        yield return Case("too long head", $"GET /health HTTP/1.1\r\nX: {new string('a', (8 * 1024) - 25)}", new Answer(431, "Request Header Fields Too Large\n"));
        yield return Case("large body", Request("POST", "/format", $"[{string.Join(',', Enumerable.Range(0, 60_000))}]"), new Answer(200, $"[\n  {string.Join(",\n  ", Enumerable.Range(0, 60_000))}\n]".ReplaceLineEndings() + "\n"));
        yield return Case(
            "many requests at once",
            string.Concat(Enumerable.Repeat(Request("GET", "/health", close: false), 100)) + Request("GET", "/items/7"),
            [.. Enumerable.Repeat(new Answer(200, "ok\n", IsOpen: true), 100), new Answer(200, "[1, 2]\n")]);
        yield return Case("no request", "");
        yield return Case("incomplete head", "GET /health HT", new Answer(400, BadRequest));
        yield return Case("incomplete body", Request("POST", "/format", nested)[..^3], new Answer(400, BadRequest));

        static (string, byte[][], Answer[]) Case(string name, string request, params Answer[] answers) => (name, [Encoding.UTF8.GetBytes(request)], answers);
    }

    /// <summary>A running server.</summary>
    internal sealed class Server : IDisposable
    {
        private static readonly TimeSpan Limit = TimeSpan.FromSeconds(60);

        private readonly Process _process;
        private readonly Task<string> _errors;
        private readonly int _port;

        public Server(int threads, string program, params string[] arguments)
        {
            var start = new ProcessStartInfo(program, arguments) { RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true };
            _process = Process.Start(start)!;
            _errors = OnOwnThread(_process.StandardError.ReadToEnd);
            _process.StandardInput.Write($"0\n{threads}\n");
            _process.StandardInput.Close();
            var line = OnOwnThread(_process.StandardOutput.ReadLine);
            if (!line.Wait(Limit) || line.Result?.StartsWith("listening on 127.0.0.1:", StringComparison.Ordinal) != true)
            {
                // Nobody disposes an object whose constructor fails. A server that still runs would also keep its file from being
                // deleted, and that error would hide this one.
                string state = _process.HasExited ? $"it ended with status {_process.ExitCode}" : "it still runs";
                string output = line.IsCompleted ? $"'{line.Result}'" : "nothing";
                Dispose();
                Assert.Fail($"The server does not start: {state} and wrote {output}. Errors: {(_errors.Wait(Limit) ? _errors.Result : "unknown")}");
            }

            _port = int.Parse(line.Result!.Split(':')[1]);
        }

        /// <summary>Other tests can keep every thread of the pool waiting for longer than the time limit.</summary>
        private static Task<T> OnOwnThread<T>(Func<T> read) =>
            Task.Factory.StartNew(read, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);

        public string Send(string request) => Send([Encoding.UTF8.GetBytes(request)]);

        /// <summary>Returns everything that the server sends until it closes the connection.</summary>
        public string Send(byte[][] parts)
        {
            using var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
            socket.ReceiveTimeout = (int)Limit.TotalMilliseconds;
            socket.Connect(IPAddress.Loopback, _port);
            foreach (byte[] part in parts)
            {
                socket.Send(part);
            }

            socket.Shutdown(SocketShutdown.Send);
            using var answer = new MemoryStream();
            byte[] buffer = new byte[64 * 1024];
            for (int count; (count = socket.Receive(buffer)) > 0;)
            {
                answer.Write(buffer, 0, count);
            }

            return Encoding.UTF8.GetString(answer.ToArray());
        }

        public (int Status, string Errors) WaitForEnd()
        {
            Assert.True(_process.WaitForExit(Limit), "the server does not end");
            return (_process.ExitCode, _errors.Result);
        }

        public void Dispose()
        {
            if (!_process.HasExited)
            {
                _process.Kill();
                _process.WaitForExit();
            }

            _process.Dispose();
        }
    }
}
