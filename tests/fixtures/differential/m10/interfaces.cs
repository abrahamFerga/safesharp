using System;
using System.Collections.Generic;
using System.Diagnostics.Contracts;

// Methods with code in interfaces and static abstract ones, on classes, structs and generic types.
interface IShape
{
    [Pure]
    int Area();

    [Pure]
    int Twice() => Area() * 2;

    [Pure]
    string Describe(string prefix)
    {
        string text = prefix;
        for (int i = 0; i < 2; i++)
        {
            text += Twice() + (i == 0 ? "," : "");
        }

        return text;
    }

    void Grow(int by) => Console.WriteLine($"cannot grow by {by}");
}

interface IMonoid<T>
{
    static abstract T Zero();

    static abstract T Add(T a, T b);

    T Value();

    T Doubled() => Value();
}

interface ICounter
{
    int Next();

    int NextTwo()
    {
        int first = Next();
        return first * 100 + Next();
    }
}

sealed class Square : IShape
{
    private int _side;

    public Square(int side)
    {
        _side = side;
    }

    public int Area() => _side * _side;

    public void Grow(int by) => _side += by;
}

struct Line : IShape
{
    public int Length;

    public int Area() => 0;

    public int Twice() => Length;
}

struct Dot : IShape
{
    public int Size;

    public readonly int Area() => Size;
}

sealed class Counter : ICounter
{
    private int _count = 0;

    public int Next() => ++_count;
}

sealed class Box<T> : IShape
{
    public T Item;

    public Box(T item)
    {
        Item = item;
    }

    public int Area() => 9;
}

readonly struct Whole : IMonoid<int>
{
    private readonly int _value;

    public Whole(int value)
    {
        _value = value;
    }

    public static int Zero() => 0;

    public static int Add(int a, int b) => a + b;

    public int Value() => _value;
}

sealed class Words : IMonoid<string>
{
    private readonly string _text;

    public Words(string text)
    {
        _text = text;
    }

    public static string Zero() => "";

    public static string Add(string a, string b) => a + b;

    public string Value() => _text;

    public string Doubled() => _text + _text;
}

static class Program
{
    static void Show<T>(in T shape)
        where T : IShape
    {
        Console.WriteLine(shape.Describe("area ") + "/" + shape.Twice());
    }

    static void Grow<T>(ref T shape)
        where T : IShape
    {
        shape.Grow(1);
        Console.WriteLine(shape.Twice());
    }

    static int Count<T>(ref T counter)
        where T : ICounter => counter.NextTwo() + counter.NextTwo();

    static int Sum<T>(List<T> items)
        where T : IMonoid<int>
    {
        int sum = T.Zero();
        for (int i = 0; i < items.Count; i++)
        {
            sum = T.Add(sum, items[i].Doubled());
        }

        return sum;
    }

    static string Fold<T>(ref T word)
        where T : IMonoid<string> => T.Add(T.Add(T.Zero(), word.Doubled()), word.Value());

    static void Main()
    {
        var square = new Square(3);
        Show(in square);
        Grow(ref square);
        var line = new Line { Length = 4 };
        Show(in line);
        Grow(ref line);
        var dot = new Dot { Size = 5 };
        Show(in dot);
        Grow(ref dot);
        var box = new Box<string>("s");
        Show(in box);
        var other = new Box<int>(1);
        Grow(ref other);
        var counter = new Counter();
        Console.WriteLine(Count(ref counter));
        var numbers = new List<Whole>();
        numbers.Add(new Whole(4));
        numbers.Add(new Whole(5));
        Console.WriteLine(Sum(numbers));
        var words = new Words("ab");
        Console.WriteLine(Fold(ref words));
    }
}
