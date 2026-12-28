using System;
using SafeSharp;

// The server and its client in one program. The first byte of a connection says what the server does with it. Only the client
// writes to the output, so that its order is always the same.
internal sealed class Peers : IWork<Listener>
{
    private const int Size = 65536;
    private const int Large = 3000000;

    public void Run(int thread, in Listener listener)
    {
        if (thread == 0)
        {
            Serve(in listener);
        }
        else
        {
            Ask(listener.Port);
        }
    }

    private static void Serve(in Listener listener)
    {
        bool isOpen = true;
        while (isOpen)
        {
            using var connection = listener.Accept(out var error);
            if (connection == null)
            {
                Console.WriteLine($"accept: {(int)error}");
                return;
            }

            isOpen = Answer(in connection);
        }
    }

    private static bool Answer(in Connection connection)
    {
        var kind = new byte[1];
        if (connection.Read(ref kind, 0, 1, out _) == 0)
        {
            return true;
        }

        switch (kind[0])
        {
            case (byte)'e': // Gives everything back.
                var buffer = new byte[7];
                int received = connection.Read(ref buffer, 2, 5, out _);
                while (received > 0 && connection.Write(in buffer, 2, received, out _))
                {
                    received = connection.Read(ref buffer, 2, 5, out _);
                }

                return true;
            case (byte)'c': // Counts, and says how many.
                int total = 0;
                uint sum = Sum(in connection, ref total);
                var answer = new byte[8];
                Put(ref answer, 0, (uint)total);
                Put(ref answer, 4, sum);
                connection.Write(in answer, 0, 8, out _);
                return true;
            case (byte)'l': // Sends much, in one call.
                var large = new byte[Large];
                Fill(ref large);
                connection.Write(in large, 0, Large, out _);
                return true;
            case (byte)'s': // Says nothing until the other side goes.
                connection.Read(ref kind, 0, 1, out _);
                return true;
            case (byte)'q':
                return false;
            default: // Closes at once.
                return true;
        }
    }

    private static void Ask(int port)
    {
        Echo(port);
        Count(port);
        ReadLarge(port);
        ReadFromSilent(port);
        WriteToClosed(port);
        OpenMany(port);
        using var last = Start(port, 'q', 10000);
    }

    private static Connection? Start(int port, char kind, int timeout)
    {
        var connection = Connection.Open("127.0.0.1", port, timeout, out var error);
        if (connection == null)
        {
            Console.WriteLine($"{kind}: not connected, {(int)error}");
            return connection; // Null. The compiler does not know that, and would ask what closes the connection.
        }

        var first = new byte[1];
        first[0] = (byte)kind;
        if (!connection.Write(in first, 0, 1, out error))
        {
            Console.WriteLine($"{kind}: not written, {(int)error}");
        }

        return connection;
    }

    private static void Echo(int port)
    {
        using var connection = Start(port, 'e', 10000);
        if (connection == null)
        {
            return;
        }

        var bytes = new byte[26];
        for (int i = 0; i < 26; i++)
        {
            bytes[i] = (byte)('a' + i);
        }

        for (int i = 0; i < 26; i += 13)
        {
            Console.WriteLine($"written: {connection.Write(in bytes, i, 13, out var error)} {(int)error}");
        }

        Console.WriteLine($"nothing: {connection.Write(in bytes, 26, 0, out var none)} {(int)none}, {connection.Read(ref bytes, 0, 0, out none)} {(int)none}");
        Console.WriteLine($"finished: {connection.FinishWriting(out var first)} {(int)first}");
        Console.WriteLine($"written after that: {connection.Write(in bytes, 0, 1, out var late)} {(int)late}");
        string text = "";
        var part = new byte[30];
        int received = connection.Read(ref part, 1, 29, out var end);
        while (received > 0)
        {
            for (int i = 1; i <= received; i++)
            {
                text += ((char)part[i]).ToString();
            }

            received = connection.Read(ref part, 1, 29, out end);
        }

        Console.WriteLine($"echo: {text}, then {(int)end}, and again {connection.Read(ref part, 0, 30, out end)} {(int)end}");
    }

    private static void Count(int port)
    {
        using var connection = Start(port, 'c', 10000);
        if (connection == null)
        {
            return;
        }

        var large = new byte[Large];
        Fill(ref large);
        Console.WriteLine($"large: {connection.Write(in large, 0, Large, out var error)} {(int)error}");
        connection.FinishWriting(out error);
        var answer = new byte[8];
        int end = 0;
        while (end < 8)
        {
            int start = end;
            int received = connection.Read(ref answer, start, 8 - start, out error);
            if (received == 0)
            {
                break;
            }

            end += received;
        }

        Console.WriteLine($"counted: {Take(in answer, 0)}, sum {Take(in answer, 4)}, error {(int)error}");
    }

    private static void ReadLarge(int port)
    {
        using var connection = Start(port, 'l', 10000);
        if (connection == null)
        {
            return;
        }

        int total = 0;
        uint sum = Sum(in connection, ref total);
        Console.WriteLine($"received: {total}, sum {sum}");
    }

    private static void ReadFromSilent(int port)
    {
        using var connection = Start(port, 's', 500);
        if (connection == null)
        {
            return;
        }

        var bytes = new byte[1];
        Console.WriteLine($"silent: {connection.Read(ref bytes, 0, 1, out var error)} {(int)error}");
    }

    private static void WriteToClosed(int port)
    {
        using var connection = Start(port, 'x', 10000);
        if (connection == null)
        {
            return;
        }

        var bytes = new byte[1000];
        Console.WriteLine($"closed: {connection.Read(ref bytes, 0, 1000, out var error)} {(int)error}");

        // The system only learns from the answer to the first bytes that nobody reads them.
        int count = 0;
        while (count < 1000000 && connection.Write(in bytes, 0, 1000, out error))
        {
            count++;
        }

        Console.WriteLine($"write to closed: {count < 1000000} {(int)error}");
    }

    private static void OpenMany(int port)
    {
        int count = 0;
        for (int i = 0; i < 300; i++)
        {
            using var connection = Start(port, i % 2 == 0 ? 'x' : 's', 10000);
            if (connection == null)
            {
                break;
            }

            if (i % 3 == 0)
            {
                continue; // Closes it here as well.
            }

            count++;
        }

        Console.WriteLine($"many: {count}");
    }

    private static uint Sum(in Connection connection, ref int total)
    {
        var buffer = new byte[Size];
        uint sum = 0;
        int received = connection.Read(ref buffer, 0, Size, out _);
        while (received > 0)
        {
            total += received;
            for (int i = 0; i < received; i++)
            {
                sum = sum * 31 + buffer[i];
            }

            received = connection.Read(ref buffer, 0, Size, out _);
        }

        return sum;
    }

    private static void Fill(ref byte[] bytes)
    {
        for (int i = 0; i < bytes.Length; i++)
        {
            bytes[i] = (byte)(i * 7 % 251);
        }
    }

    private static void Put(ref byte[] bytes, int start, uint value)
    {
        for (int i = 0; i < 4; i++)
        {
            bytes[start + i] = (byte)(value >> (i * 8));
        }
    }

    private static uint Take(in byte[] bytes, int start)
    {
        uint value = 0;
        for (int i = 0; i < 4; i++)
        {
            value |= (uint)bytes[start + i] << (i * 8);
        }

        return value;
    }
}

internal static class Program
{
    private static int Main()
    {
        using var listener = Listener.Open("127.0.0.1", 0, 10000, out var error);
        if (listener == null)
        {
            Console.WriteLine($"not listening: {(int)error}");
            return 1;
        }

        var peers = new Peers();
        Threads.Run(2, in peers, in listener);
        return 0;
    }
}
