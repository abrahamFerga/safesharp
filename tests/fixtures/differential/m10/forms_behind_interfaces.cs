using System;
using System.Collections.Generic;
using System.Diagnostics.Contracts;

// Objects behind an interface together with code in the interface, patterns that look inside, '??=', '?.', '[…]' and 'params'.
interface IShape
{
    [Pure]
    int Area();

    [Pure]
    int Twice() => Area() * 2;

    [Pure]
    string? Name() => null;

    void Grow(int by) => Console.WriteLine($"cannot grow by {by}");

    int Report()
    {
        Grow(1);
        return Twice();
    }
}

interface IFrom<T>
{
    bool Same(T other)
    {
        Console.WriteLine("default");
        return false;
    }
}

sealed class Square : IShape
{
    public int Side;
    public string Label = "s";

    public int Area() => Side * Side;

    public string? Name() => "square";

    public void Grow(int by) => Side += by;
}

sealed class Fixed : IShape
{
    public int Area() => 5;

    public int Twice() => 100;
}

sealed class Holder<T>(T value) : IShape
{
    public T Value = value;

    public int Area() => 40;
}

sealed class Pair(IShape left, IShape right) : IShape
{
    public IShape Left = left;
    public IShape Right = right;

    public int Area() => Left.Area() + Right.Area();

    public int Report() => Left.Report() - Right.Report();
}

sealed class Three : IFrom<int>
{
    public bool Same(int other) => other == 3;
}

sealed class Of<T>(T value) : IFrom<T>
{
    public T Value = value;
}

sealed class Room
{
    public IShape? Shape;
    public IShape?[] Others = [new Square { Side = 1 }, new Fixed()];
}

static class Program
{
    static int ReportOf(ref IShape shape) => shape.Report();

    static int TwiceOf<T>(in T shape)
        where T : IShape => shape.Twice();

    static int ByAnExtension(this IShape shape, int factor) => shape.Twice() * factor;

    static int Sum(params IShape?[] shapes)
    {
        int sum = 0;
        foreach (var shape in shapes)
        {
            sum += shape?.Twice() ?? 1000;
        }

        return sum;
    }

    static int Kind(in IShape? shape) => shape switch
    {
        null => 0,
        Square { Side: 2 } => 1,
        Square { Side: > 5, Label: "big" } => 2,
        Square { Side: var side } when side < 0 => side,
        Square => 3,
        Pair { Left: Square { Side: 1 }, Right: Fixed } => 4,
        Holder<int> { Value: 7 } or Holder<string> => 5,
        not Pair => 6,
        _ => 7,
    };

    static int Changed(ref IShape shape)
    {
        switch (shape)
        {
            case Square { Side: 1 } square:
                square.Side = 10;
                return 1;
            case Square square when square.Side > 9:
                square.Side = 3;
                return square.Side;
            case Holder<int> { Value: > 1 } holder:
                return holder.Value--;
            default:
                return -1;
        }
    }

    static Square? Take(IShape shape) => shape is Square { Side: > 1 } square ? square : null;

    static int InRoom(in Room room) => room switch
    {
        { Shape: Square { Side: 2 } } => 1,
        { Shape: Square } => 2,
        { Shape: null, Others: [Square, Fixed] } => 3,
        { Shape: null } => 4,
        _ => 5,
    };

    static int OrThrow(in IShape shape) => shape switch
    {
        Square { Side: > 2 } square => square.Side,
        Fixed => 5,
        _ => throw new InvalidOperationException("another shape"),
    };

    static void Main()
    {
        List<IShape> shapes = [new Square { Side = 3 }, new Fixed(), new Holder<int>(7), new Holder<string>("a"), new Pair(new Square { Side = 1 }, new Fixed())];
        for (int i = 0; i < shapes.Count; i++)
        {
            Console.WriteLine($"{shapes[i].Twice()} {shapes[i].Name() ?? "none"} {shapes[i].ByAnExtension(3)}");
            shapes[i].Grow(2);
            Console.WriteLine(shapes[i].Report());
        }

        Console.WriteLine(shapes[^1].Area());
        IShape one = new Square { Side = 1 };
        Console.WriteLine($"{ReportOf(ref one)} {TwiceOf(in one)}");
        one = new Fixed();
        Console.WriteLine($"{ReportOf(ref one)} {TwiceOf(in one)}");

        IShape?[] some = [null, new Square { Side = 2 }, new Square { Side = 6, Label = "big" }, new Square { Side = 6 }, new Square { Side = -4 },
            new Pair(new Square { Side = 1 }, new Fixed()), new Holder<int>(7), new Holder<string>("b"), new Holder<int>(8), new Pair(new Fixed(), new Fixed())];
        string kinds = "";
        for (int i = 0; i < some.Length; i++)
        {
            kinds += Kind(in some[i]) + " ";
        }

        Console.WriteLine(kinds);
        Console.WriteLine(Sum(some) + " " + Sum(new Square { Side = 9 }, new Fixed()) + " " + Sum());

        one = new Square { Side = 1 };
        Console.WriteLine($"{Changed(ref one)} {Changed(ref one)} {Changed(ref one)}");
        one = new Holder<int>(2);
        Console.WriteLine($"{Changed(ref one)} {Changed(ref one)}");
        Console.WriteLine($"{Take(new Square { Side = 7 })?.Side ?? -1} {Take(new Square())?.Side ?? -1} {Take(new Fixed())?.Side ?? -1}");

        var room = new Room();
        Console.WriteLine(InRoom(in room));
        room.Shape ??= new Square { Side = 2 };
        room.Shape ??= new Fixed();
        Console.WriteLine($"{InRoom(in room)} {room.Shape?.Twice() ?? 0}");
        room.Shape = new Fixed();
        Console.WriteLine($"{InRoom(in room)} {(room.Shape is { } inside ? inside.Area() : 0)}");
        room.Shape = null;
        room.Others = [];
        Console.WriteLine($"{InRoom(in room)} {room.Shape?.Name()?.Length ?? -1}");

        IFrom<int> from = new Three();
        Console.WriteLine(from.Same(3));
        from = new Of<int>(3);
        Console.WriteLine(from.Same(3));
        Console.WriteLine(from is Of<int> { Value: 3 });

        one = new Square { Side = 4 };
        Console.WriteLine(OrThrow(in one));
    }
}
