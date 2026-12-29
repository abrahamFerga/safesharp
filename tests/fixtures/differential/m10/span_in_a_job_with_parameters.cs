using System;
using SafeSharp;
using static H;

sealed class J(int[] d, Shared<Channel<int>> o) : IJob
{
    public void Run()
    {
        int t = 0;
        foreach (int x in d.AsSpan(1))
            t += x;
        o.Value.Send(t);
    }
}

static class H
{
    public static void W(int v)
    {
        Console.Write(v + " ");
    }

    public static void W(string? v)
    {
        Console.Write("[" + (v ?? "null") + "] ");
    }

    public static void W(bool v)
    {
        Console.Write(v ? "T " : "F ");
    }
}

static class Program
{
    static void Main()
    {
        var o = new Shared<Channel<int>>(new Channel<int>(1));
        int[] d = [1, 2, 3];
        d.AsSpan()[1] = 9;
        using (var w = Threads.Start(new J(d, o)))
        {
            if (o.Value.Receive(out var r))
                W(r);
        }

        Console.WriteLine();
    }
}
