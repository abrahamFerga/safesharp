using System;
using SafeSharp;

static class Program
{
    static bool IsPrefix(ReadOnlySpan<byte> text, ReadOnlySpan<byte> start) => text.Length >= start.Length && text.Slice(0, start.Length).SequenceEqual(start);

    static int Main(string[] args)
    {
        ReadOnlySpan<string> all = args.AsSpan();
        Console.WriteLine($"{all.Length} {all.IndexOf("x")}");
        foreach (string arg in args.AsSpan())
        {
            Console.WriteLine(arg.AsSpan(0, 1).ToString());
        }

        string? variable = Environment.GetEnvironmentVariable("SAFESHARP_TEST_THAT_NOBODY_SETS");
        ReadOnlySpan<char> value = variable ?? "none";
        Console.WriteLine(value.Slice(1, 2).ToString());

        using var listener = Listener.Open(0, 10000, out _);
        if (listener == null)
        {
            return 1;
        }

        using var client = Connection.Open("127.0.0.1", listener.Port, 10000, out _);
        using var server = listener.Accept(out _);
        if (client == null || server == null)
        {
            return 2;
        }

        // A part of an array is written, and read into the middle of another one.
        byte[] sent = new byte[12];
        "GET /abc now"u8.CopyTo(sent);
        if (!client.Write(in sent, 4, 5, out _))
        {
            return 3;
        }

        byte[] buffer = new byte[16];
        buffer.AsSpan().Fill(46);
        int count = 0;
        while (count < 5)
        {
            int read = server.Read(ref buffer, 3 + count, 5 - count, out _);
            if (read == 0)
            {
                return 4;
            }

            count += read;
        }

        ReadOnlySpan<byte> got = buffer.AsSpan(3, count);
        Console.WriteLine($"{(IsPrefix(got, "/ab"u8) ? 1 : 0)} {got.IndexOf((byte)'b')} {buffer[2]} {buffer[8]}");

        // The span is not used any more, so the array can be read into again.
        Span<byte> answer = buffer;
        answer.Slice(3, 5).Sort();
        if (!server.Write(in buffer, 3, 5, out _) || !server.FinishWriting(out _))
        {
            return 5;
        }

        int back = 0;
        int last = client.Read(ref sent, 0, 12, out _);
        while (last > 0)
        {
            back += last;
            last = client.Read(ref sent, back, 12 - back, out _);
        }

        foreach (byte b in sent.AsSpan(0, back))
        {
            Console.Write($"{b} ");
        }

        Console.WriteLine();
        return 0;
    }
}
