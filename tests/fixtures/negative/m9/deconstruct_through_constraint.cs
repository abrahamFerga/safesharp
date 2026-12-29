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
    static int Sum<T>(in T pair) where T : IPair
    {
        var (x, y) = pair;
        return x + y;
    }

    static void Main()
    {
        var pair = new Pair();
        Console.WriteLine(Sum(in pair));
    }
}
