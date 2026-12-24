using System;
using SafeSharp;

namespace Api;

// Reads two lines from the standard input: the port, where 0 means any that is free, and the number of threads. Then it
// answers requests until one of them is POST /stop.
internal static class Program
{
    // How many milliseconds a silent client can hold up a thread.
    private const int Timeout = 5_000;

    private static int Main()
    {
        int port = ParseNumber(Console.ReadLine(), 65_535);
        int threads = ParseNumber(Console.ReadLine(), 1_024);
        if (port < 0 || threads < 1)
        {
            Console.WriteLine("error: expected a line with the port and one with the number of threads");
            return 2;
        }

        using var listener = Listener.Open(port, Timeout, out var error);
        if (listener == null)
        {
            Console.WriteLine(error == IoError.AlreadyInUse ? "error: the port is in use" : "error: cannot listen on this port");
            return 1;
        }

        Console.WriteLine($"listening on 127.0.0.1:{listener.Port}");
        var server = new Server();
        Threads.Run(threads, in server, in listener);
        return 0;
    }

    // -1 if the text is not a number from 0 to the limit.
    private static int ParseNumber(string? text, int limit)
    {
        if (string.IsNullOrEmpty(text) || text.Length > 6)
        {
            return -1;
        }

        int number = 0;
        foreach (char c in text)
        {
            if (c is < '0' or > '9')
            {
                return -1;
            }

            number = number * 10 + c - '0';
        }

        return number <= limit ? number : -1;
    }
}
