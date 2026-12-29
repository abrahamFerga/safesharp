using System;
using SafeSharp;
using System.Collections.Generic;
using static H;

sealed class Nt
{
    public int V;
}

sealed class Jb(Shared<Channel<(int, Shared<Nt>? )>> inp, Shared<Channel<int?>> outp, int? add) : IJob
{
    public void Run()
    {
        while (inp.Value.Receive(out var m))
        {
            var(k, n) = m;
            outp.Value.Send(n is { Value.V: > 1 } ? n.Value.V + k + (add ?? 0) : null);
        }

        outp.Value.Complete();
    }
}

sealed class Lj(Shared<Locked<List<int>>> l, int v) : IJob
{
    public void Run()
    {
        static int Sq(int x) => x * x;
        var a = new Ad
        {
            V = Sq(v)
        };
        l.Value.Change(ref a);
    }
}

struct Ad : IChange<List<int>>
{
    public int V;
    public void Change(ref List<int> c)
    {
        c.Add(V);
    }
}

struct Su : IChange<List<int>>
{
    public int V;
    public void Change(ref List<int> c)
    {
        foreach (int i in c)
            V += i;
        V += c[^1] > 0 ? 1 : 0;
    }
}

static class U
{
    public static bool Put<T>(this Shared<Channel<T>> c, T v) => c.Value.Send(v);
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
        var i = new Shared<Channel<(int, Shared<Nt>? )>>(new Channel<(int, Shared<Nt>? )>(2));
        var o = new Shared<Channel<int?>>(new Channel<int?>(9));
        using (var w = Threads.Start(new Jb(i, o, 1)))
        {
            i.Value.Send((1, new Shared<Nt>(new Nt { V = 5 })));
            i.Value.Send((2, null));
            i.Value.Send((3, new Shared<Nt>(new Nt { V = 1 })));
            i.Value.Complete();
        }

        while (o.Value.Receive(out var r))
            W(r ?? -1);
        var l = new Shared<Locked<List<int>>>(new Locked<List<int>>([]));
        using (var a = Threads.Start(new Lj(l, 2)))
        using (var b = Threads.Start(new Lj(l, 3)))
        {
            W("s");
        }

        var s = new Su();
        l.Value.Change(ref s);
        W(s.V);
        Console.WriteLine();
    }
}
