using System;
using System.Collections.Generic;
using System.Diagnostics.Contracts;
using static H;

interface I
{
    [Pure]
    int V();
    void Set(int v);
    int Sum(int n)
    {
        int s = 0;
        U.Each(n, i => s += V() + i);
        return s;
    }

    void Grow(int n) => U.Each(n, i => Set(V() + i));
}

sealed class A : I
{
    int _v = 2;
    public int V() => _v;
    public void Set(int v) => _v = v;
}

sealed class B : I
{
    public string S = "b";
    public int V() => S.Length;
    public void Set(int v) => S += v;
    public int Sum(int n) => -n;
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
        I i = new A();
        W(i.Sum(3));
        i.Grow(3);
        W(i.V());
        i = new B();
        W(i.Sum(3));
        i.Grow(2);
        W(i.V());
        List<I> l = [new A(), new B()];
        foreach (var x in l)
            W(x.Sum(2));
        Console.WriteLine();
    }
}
