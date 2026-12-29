using System;

struct Holder
{
    public int[]? Items;
    public int K;

    public void Deconstruct(out int x, out int y)
    {
        x = K;
        y = Items!.Length;
        K = 100;
    }
}

static class Q { public static int Set(ref Holder h) { h.K = 9; return 1; } }

static class Program
{
    static void Main()
    {
        var s = new Holder { Items = new int[3], K = 2 };
        var (a, b) = s;
        Console.WriteLine(a + b + s.K);
    }
}
