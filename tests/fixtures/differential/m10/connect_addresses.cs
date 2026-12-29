using System;
using SafeSharp;

// Which texts are addresses, and what happens where nobody listens. 127.77.0.1 is this computer, too, but no other test uses it.
internal static class Program
{
    private static int Main()
    {
        int port = 1;
        using (var first = Listener.Open("127.77.0.1", 0, 10000, out var error))
        {
            if (first == null)
            {
                Console.WriteLine($"not listening: {(int)error}");
                return 1;
            }

            port = first.Port;
            using var second = Listener.Open("127.77.0.1", port, 10000, out error);
            Console.WriteLine($"second: {second == null} {(int)error}");
            using var client = Connection.Open("127.77.0.1", port, 10000, out error);
            Console.WriteLine($"client: {client != null} {(int)error}");
            using var server = first.Accept(out error);
            Console.WriteLine($"server: {server != null} {(int)error}");
        }

        for (int i = 0; i < 2; i++)
        {
            using var refused = Connection.Open("127.77.0.1", port, 10000, out var error);
            Console.WriteLine($"refused: {refused == null} {(int)error}");
        }

        Try("");
        Try("127");
        Try("127.1");
        Try("127.0.0");
        Try("127.0.0.");
        Try("127.0.0.1.");
        Try("127.0.0.1.1");
        Try("127..0.1");
        Try(".127.0.0.1");
        Try("127.0.0.01");
        Try("0127.0.0.1");
        Try("00.0.0.0");
        Try("127.0.0.256");
        Try("127.0.0.999");
        Try("127.0.0.0001");
        Try("4294967295");
        Try("0x7F.0.0.1");
        Try("127.0.0.-1");
        Try("127.0.0.+1");
        Try(" 127.0.0.1");
        Try("127.0.0.1 ");
        Try("127.0.0.1\0");
        Try("127.0.0.1:80");
        Try("127.0.0.\u0661"); // A digit, but not one of ASCII.
        Try("::1");
        Try("localhost");
        using var nowhere = Connection.Open("0.0.0.0", port, 10000, out var none);
        Console.WriteLine($"0.0.0.0: {nowhere == null} {(int)none}");
        return 0;
    }

    private static void Try(string address)
    {
        using var client = Connection.Open(address, 1, 1, out var error);
        using var listener = Listener.Open(address, 0, 1, out var other);
        Console.WriteLine($"{address.Length}: {client == null} {(int)error} {listener == null} {(int)other}");
    }
}
