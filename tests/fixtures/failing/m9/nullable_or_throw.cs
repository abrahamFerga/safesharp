using System;

sealed class Box { public int Value = 3; }

static class Program
{
    static int Get(int? x) => x ?? throw new InvalidOperationException("none");

    static int? Either(int? x, int? y) => x ?? y ?? throw new InvalidOperationException("none");

    static (int, string) Pair(bool b) => b ? (1, "a") : throw new InvalidOperationException("no pair");

    static int? Four(bool b) => b ? 4 : throw new InvalidOperationException("no number");

    static (Box, int) Boxed(Box? b) => (b ?? throw new InvalidOperationException("no box"), 5);

    static void Main()
    {
        Console.WriteLine($"{Get(3)} {Either(null, 4)!.Value} {Pair(true).Item2} {Four(true)!.Value}");
        (int, int)? t = (1, 2);
        var (a, b) = t ?? throw new InvalidOperationException("no tuple");
        var (box, k) = Boxed(new Box());
        Console.WriteLine($"{a} {b} {box.Value + k}");
        int? n = null;
        n = n ?? throw new InvalidOperationException("last");
        Console.WriteLine("not here");
    }
}
