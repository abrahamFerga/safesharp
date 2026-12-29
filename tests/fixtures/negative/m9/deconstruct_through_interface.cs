using System;

interface IPair
{
    void Deconstruct(out int a, out int b);
}

sealed class Pair : IPair
{
    public void Deconstruct(out int a, out int b)
    {
        a = 1;
        b = 2;
    }
}

static class Program
{
    static void Main()
    {
        IPair pair = new Pair();
        var (x, y) = pair;
        Console.WriteLine(x + y);
    }
}
