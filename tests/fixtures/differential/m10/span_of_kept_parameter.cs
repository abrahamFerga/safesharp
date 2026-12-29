using System;
using static H;

sealed class Bag(int[] items, string? name)
{
    public Span<int> All => items;
    public ReadOnlySpan<int> Rd => items.AsSpan(1);
    public int N => items.Length;

    public void Set(int i, int v)
    {
        items.AsSpan()[i] = v;
    }

    public int First()
    {
        ReadOnlySpan<int> s = items;
        return s[0];
    }

    public int NameLen() => name?.AsSpan().Length ?? -1;
    public string Nm() => (name ?? "none").AsSpan(1).ToString();
}

sealed class N
{
    public int V;
    public string S = "";
    public N? X;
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
        var b = new Bag([1, 2, 3], null);
        b.All[0] = 5;
        W(b.First());
        b.Set(1, 8);
        W(b.Rd[0]);
        W(b.N);
        W(b.NameLen());
        W(b.Nm());
        W(new Bag([1], "ab").NameLen());
        W(b?.Rd.Length ?? 0);
        Console.WriteLine();
    }
}
