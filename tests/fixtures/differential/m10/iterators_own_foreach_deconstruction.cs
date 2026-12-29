using System;
using static H;

struct Pt
{
    public int A;
    public string? B;
    public void Deconstruct(out int a, out string? b)
    {
        a = A;
        b = B;
    }
}

struct En
{
    int _i;
    public bool MoveNext() => ++_i < 4;
    public (int A, string? B) Current => (_i, _i == 2 ? null : "e" + _i);
}

struct Rg
{
    public En GetEnumerator() => new En();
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
        foreach (var(a, b)in new Rg())
        {
            W(a);
            W(b ?? "-");
            W(b?.Length ?? 0);
            if (b is ['e', var c])
            {
                W(c == '3' ? 1 : 0);
            }
        }

        foreach ((int a, _)in new Rg())
        {
            W(a);
        }

        foreach (var t in new Rg())
        {
            if (t is (>= 2, var z))
            {
                W(z ?? "z");
            }

            var(p, q) = t;
            W(p);
            W(q ?? "q");
        }

        Console.WriteLine();
    }
}
