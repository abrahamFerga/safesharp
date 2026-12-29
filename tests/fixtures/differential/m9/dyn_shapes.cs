using System;
using System.Collections.Generic;
using System.Diagnostics.Contracts;

interface IShape
{
    [Pure]
    int Area();

    void Grow(int by);

    string Name(string prefix);
}

sealed class Square : IShape
{
    public int A;

    public int Area() => A * A;

    public void Grow(int by) { A += by; }

    public string Name(string prefix) => prefix + "square " + A;
}

sealed class Rect : IShape
{
    public int W;
    public int H;
    public string Label = "";

    public int Area() => W * H;

    public void Grow(int by)
    {
        W += by;
        H += by;
    }

    public string Name(string prefix) => prefix + "rect " + Label;
}

// Nothing in it, so the number of its class is all that an object has.
sealed class Dot : IShape
{
    public int Area() => 0;

    public void Grow(int by) { }

    public string Name(string prefix) => prefix + "dot";
}

// Never behind the interface.
sealed class Unused : IShape
{
    public long Wide = 1;

    public int Area() => 1;

    public void Grow(int by) { Wide += by; }

    public string Name(string prefix) => "unused";
}

sealed class Drawing
{
    public IShape Main = new Dot();
    public IShape? Other;
    public IShape?[] More = new IShape?[2];

    public int Total()
    {
        int sum = Main.Area();
        if (Other != null)
        {
            sum += Other.Area();
        }

        foreach (IShape? shape in More)
        {
            if (shape is not null)
            {
                sum += shape.Area();
            }
        }

        return sum;
    }

    public IShape First() => Main;
}

static class Program
{
    static int Total(in IShape a, in IShape b) => a.Area() + b.Area();

    static int Look(in IShape? shape) => shape == null ? -1 : shape.Area();

    static IShape Make(int n)
    {
        if (n % 3 == 0)
        {
            return new Square { A = n };
        }

        if (n % 3 == 1)
        {
            return new Rect { W = n, H = 2, Label = "r" + n };
        }

        return new Dot();
    }

    static IShape? Maybe(int n)
    {
        if (n < 0)
        {
            return null;
        }

        return Make(n);
    }

    static void GrowTwice(ref IShape shape)
    {
        shape.Grow(1);
        shape.Grow(1);
    }

    static int Give(IShape shape)
    {
        shape.Grow(100);
        return shape.Area();
    }

    static IShape Same(IShape shape) => shape;

    static void Main()
    {
        IShape s = new Square { A = 2 };
        s.Grow(1);
        Console.WriteLine(s.Area());
        GrowTwice(ref s);
        Console.WriteLine(s.Name("grown "));

        var list = new List<IShape>();
        list.Add(new Square { A = 7 });
        for (int i = 0; i < 7; i++)
        {
            list.Add(Make(i));
        }

        foreach (IShape shape in list)
        {
            shape.Grow(1);
        }

        foreach (var shape in list)
        {
            Console.WriteLine(shape.Name("- ") + ": " + shape.Area());
        }

        list[2].Grow(10);
        Console.WriteLine(list[2].Area());

        // A class where a method only reads an interface.
        var square = new Square { A = 5 };
        Console.WriteLine(Total(square, in s));
        Console.WriteLine(Total(new Rect { W = 3, H = 3 }, square));
        Console.WriteLine(Look(square));

        IShape?[] array = new IShape?[3];
        array[0] = square;
        array[1] = Maybe(4);
        array[2] = Maybe(-1);
        Console.WriteLine(array[0]!.Area());
        Console.WriteLine(Look(in array[1]));
        Console.WriteLine(Look(in array[2]));

        var map = new Dictionary<int, IShape>();
        map[3] = new Rect { W = 2, H = 7, Label = "m" };
        map[3] = Make(9);
        map.Add(4, new Dot());
        map[4].Grow(1);
        Console.WriteLine(map[3].Area() + map[4].Area());

        var drawing = new Drawing { Other = new Square { A = 3 } };
        drawing.More[1] = Make(10);
        Console.WriteLine(drawing.Total());
        drawing.Main = s;
        drawing.Other = null;
        drawing.First().Grow(1);
        Console.WriteLine(drawing.Total());
        Console.WriteLine(drawing.First().Name("first "));
        Console.WriteLine(Give(Same(new Square { A = 1 })));
    }
}
