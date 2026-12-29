using System;
using System.Collections.Generic;
using static H;

sealed class C(int start, string name, List<int> items)
{
    int _n = 1;
    public int Sum(int n)
    {
        int s = 0;
        U.Each(n, i => s += start + i);
        return s;
    }

    public void Add(int n) => U.Each(n, i =>
    {
        start += i;
        items.Add(i);
        _n++;
    });
    public int Count() => items.Count + start + _n;
    public int Big()
    {
        int r = 0;
        items.RemoveAll(i => i < start - 100);
        items.ForEach(i => r += i > start ? 1 : name.Length);
        return r;
    }

    public string Name()
    {
        string r = "";
        U.Each(2, i => r += name + i);
        return r;
    }

    public void Both() => U.Each(2, i =>
    {
        start += Count();
        name += "x";
    });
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
        var c = new C(5, "nm", [1, 2, 9]);
        W(c.Sum(3));
        c.Add(4);
        W(c.Count());
        W(c.Big());
        W(c.Name());
        c.Both();
        W(c.Count());
        W(c.Name());
        Console.WriteLine();
    }
}
