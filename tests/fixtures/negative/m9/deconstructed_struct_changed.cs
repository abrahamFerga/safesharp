using System;

struct Holder
{
    public int[]? Items;
    public int K;

    public readonly void Deconstruct(out int x, out int y)
    {
        x = K;
        y = Items!.Length;
    }
}

static class Q { public static int Set(ref Holder h) { h.K = 9; return 1; } }

static class Program
{
    static void Main()
    {
        var s = new Holder { Items = new int[3], K = 2 };
        var ((a, b), c) = (s, Q.Set(ref s));
        Console.WriteLine(a + b + c);
    }
}
