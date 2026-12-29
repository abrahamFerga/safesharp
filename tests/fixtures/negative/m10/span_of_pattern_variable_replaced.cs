using System;

sealed class C
{
    public int[]? A;
}

static class Program
{
    static void Main()
    {
        var c = new C
        {
            A = [1]
        };
        if (c.A is { } o)
        {
            Span<int> s = o;
            c.A = null;
            s[0] = 2;
        }

        Console.WriteLine();
    }
}
