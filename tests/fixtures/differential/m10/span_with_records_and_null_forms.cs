using System;
using static H;

readonly record struct Rs(int A, string? B);
sealed class Bx
{
    public Rs[] R = [new Rs(1, "a"), new Rs(2, null)];
    public int[]? O;
    public ReadOnlySpan<Rs> V => R;
}

static class X
{
    public static int Do(Func<int> f) => f();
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
        var b = new Bx();
        W(b.V[0] is (1, "a"));
        W(b.V[1] is { B: null, A: var q } ? q : 0);
        W(b.V[0].B?.Length ?? 0);
        W(b.V[1].B ?? "nn");
        W(b?.V.Length ?? 0);
        W(b?.V[1].A ?? 0);
        W(b.O?.Length ?? -1);
        b.O ??= [3, 4];
        W(X.Do(() => b.O?.AsSpan(1).Length ?? 5));
        var c = b.V[0] with
        {
            A = 8
        };
        W(c.A);
        if (b.O is { } o)
        {
            ReadOnlySpan<int> os = o;
            W(os[0]);
        }

        if (b.O is { Length: 2 } o2)
        {
            Span<int> ow = o2;
            ow[0] = 6;
        }

        W(b.O[0]);
        Console.WriteLine();
    }
}
