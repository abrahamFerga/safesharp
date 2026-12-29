using System;

interface IShape { double Area(); }

sealed class Square : IShape { public double Side = 2; public double Area() => Side * Side; }

static class Program
{
    static (Square, int) Make() => (new Square(), 1);

    static void Main()
    {
        (IShape shape, int n) = Make();
        Console.WriteLine(shape.Area() + n);
    }
}
