using System;

sealed class Parts
{
    public int[] A = new int[2];
    public Parts? N;

    public void Deconstruct(out int x, out int y)
    {
        A = new int[2];
        N = null;
        x = 1;
        y = 2;
    }
}

static class Program
{
    static void Main()
    {
        var c = new Parts();
        var old = 0;
        (c.A[0], c.A[1]) = c;
        Console.WriteLine(c.A[0] + old);
    }
}
