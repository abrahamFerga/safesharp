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
        var c = new Parts { N = new Parts() };
        (c.N!.A[0], _) = c;
        Console.WriteLine(c.N == null);
    }
}
