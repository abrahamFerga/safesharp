using System;
using System.Collections.Generic;
using static H;

sealed class B
{
    public int V;
    public List<int> L = [1, 2, 3];
}

static class X
{
    public static int Sum(this B b)
    {
        int s = 0;
        b.L.ForEach(i => s += i + b.V);
        return s;
    }

    public static void Grow(this B b, int n)
    {
        U.Each(n, i => b.V += i);
        U.Each(1, i => b.L.Add(b.V));
    }

    public static void Drop(this B b) => b.L.RemoveAll(i => i < b.V);
    public static int Twice(this int x) => x * 2;
    public static int Map(this List<int> l, Func<int, int> f)
    {
        int s = 0;
        foreach (int i in l)
            s += f(i);
        return s;
    }

    public static T Pipe<T>(this T v, Func<T, T> f) => f(v);
    public static int Own(this B b) => b.V;
    public static B Self(this B b, Action<int> f)
    {
        f(b.V);
        return new B();
    }
}

static class U
{
    public static void Each(int n, Action<int> f)
    {
        for (int i = 0; i < n; i++)
            f(i);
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
        var b = new B();
        W(b.Sum());
        b.Grow(4);
        W(b.V);
        W(b.L.Count);
        b.Drop();
        W(b.L.Count);
        W(b.L.Map(X.Twice));
        W(b.L.Map(i => i.Twice() + b.V));
        int k = 3;
        W(k.Pipe(x => x + k));
        W(b.L.Map(i => b.Sum() + b.Own()));
        b.Self(v => W(v)).Grow(2);
        int? q = null;
        W(b?.L.Map(i => i) ?? 0);
        Console.WriteLine();
    }
}
