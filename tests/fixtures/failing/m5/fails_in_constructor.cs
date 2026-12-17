using System;

sealed class Picky { public int[] Items = new int[3]; public int Value; public Picky(int i) { Console.Write("constructor "); Value = Items[i]; } }

static class Program
{
    static int Main()
    {
        Console.Write("before ");
        var p = new Picky(5);
        return p.Value;
    }
}
