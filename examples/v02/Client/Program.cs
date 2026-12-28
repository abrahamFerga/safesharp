using System;
using SafeSharp;

namespace Client;

// Reads the address and the port of a server for HTTP/1.1 from the first two lines of the standard input. Every other line is
// a request, such as "GET /health" or "PUT /items/1 [1, 2]". All of them use one connection.
internal static class Program
{
    private const int Timeout = 5_000;

    private static int Main()
    {
        string address = Console.ReadLine() ?? "";
        int port = ParsePort(Console.ReadLine() ?? "");
        if (port == 0)
        {
            Console.WriteLine("error: expected a line with the address and one with the port");
            return 2;
        }

        using var connection = Connection.Open(address, port, Timeout, out var error);
        if (connection == null)
        {
            Console.WriteLine($"error: {Describe(error)}");
            return 1;
        }

        var reader = new ResponseReader();
        string? line = Console.ReadLine();
        while (line != null)
        {
            var request = Request.Parse(line);
            if (request == null)
            {
                Console.WriteLine("error: expected a method, a path, and perhaps a body");
                return 2;
            }

            var bytes = request.ToBytes($"{address}:{port}");
            if (!connection.Write(in bytes, 0, bytes.Length, out error))
            {
                Console.WriteLine($"error: {Describe(error)}");
                return 1;
            }

            var response = reader.Read(in connection);
            if (response == null)
            {
                Console.WriteLine($"error: {Describe(reader.Error)}");
                return 1;
            }

            Console.WriteLine($"{response.Status} {response.Body}");
            line = Console.ReadLine();
        }

        return 0;
    }

    private static string Describe(IoError error)
    {
        return error switch
        {
            IoError.InvalidAddress => "this is no address of IPv4",
            IoError.Refused => "no server listens there",
            IoError.Unreachable => "there is no way to this address",
            IoError.TimedOut => "the server does not answer in time",
            IoError.Disconnected => "the server has ended the connection",
            IoError.None => "this is no answer of HTTP/1.1 that this program knows",
            _ => "the system cannot do this",
        };
    }

    // 0 if the text is no port.
    private static int ParsePort(string text)
    {
        int port = 0;
        foreach (char c in text)
        {
            if (c is < '0' or > '9' || port > 6_553)
            {
                return 0;
            }

            port = port * 10 + c - '0';
        }

        return port <= 65_535 ? port : 0;
    }
}
