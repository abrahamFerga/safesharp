using System;
using System.Collections.Generic;
using System.Text;

interface IShape
{
    double Area();

    int Size(int factor);
}

sealed class Circle : IShape
{
    public double Radius = 1.5;

    public double Area() => Radius * Radius;

    public int Size(int factor) => checked(factor * 1000);
}

sealed class Square : IShape
{
    public string Side = "2.25";

    public double Area() => double.Parse(Side);

    public int Size(int factor) => factor > 0 ? factor : throw new ArgumentOutOfRangeException("factor", $"was {factor} for {Area():F1}");
}

static class Program
{
    static IShape? Find(int number)
    {
        if (number == 0)
        {
            return new Circle();
        }

        return number == 1 ? new Square() : null;
    }

    static IShape Get(int number) => Find(number) ?? throw new InvalidOperationException("no shape");

    static IShape Pick(bool isRound) => isRound ? new Circle() : throw new InvalidOperationException("not round");

    static int Main(string[] args)
    {
        var shapes = new List<IShape> { Get(0), Get(1), Pick(true) };
        double sum = 0;
        int sizes = 0;
        foreach (var shape in shapes)
        {
            sum += shape.Area();
            sizes = checked(sizes + shape.Size(2 + args.Length));
        }

        Console.WriteLine(sum);
        Console.WriteLine($"{sum:F3} {sizes}");
        IShape last = new Square();
        if (last is Square square)
        {
            Console.WriteLine(square.Side + checked((int)last.Area()));
        }

        return checked((byte)(sizes - 4000));
    }
}
