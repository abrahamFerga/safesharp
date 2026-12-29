using System;

interface IShape { int Area(); }

sealed class Square : IShape { public int Area() => 4; }

static class Program
{
    static (IShape, int) Make() { Console.WriteLine("made"); return (new Square(), 1); }

    static void Main()
    {
        var shapes = new IShape?[1];
        int n;
        int i = 3;
        (shapes[i], n) = Make();
        Console.WriteLine(n);
    }
}
