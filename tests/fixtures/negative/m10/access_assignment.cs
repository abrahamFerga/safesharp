using System;

sealed class A
{
    public int V;
}

static class Program
{
    static void Main()
    {
        A? a = new A();
        a?.V = 3;
        Console.WriteLine();
    }
}
