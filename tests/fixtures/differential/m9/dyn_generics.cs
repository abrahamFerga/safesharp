using System;
using System.Collections.Generic;
using System.Diagnostics.Contracts;
using SafeSharp;

interface IShape
{
    [Pure]
    int Area();
}

sealed class Square : IShape
{
    public int A = 2;

    public int Area() => A * A;
}

sealed class Rect : IShape
{
    public int W = 3;

    public int Area() => W;
}

interface IBox<T>
{
    [Pure]
    int Count();

    void Put(T value);
}

sealed class One<T> : IBox<T>
{
    private T _value;
    private int _count = 1;

    public One(T value) { _value = value; }

    public int Count() => _count;

    public void Put(T value)
    {
        _value = value;
        _count++;
    }
}

sealed class Many<T> : IBox<T>, IShape
{
    private List<T> _values = new List<T>();

    public int Count() => _values.Count;

    public void Put(T value) { _values.Add(value); }

    public int Area() => -_values.Count;
}

sealed class Numbers : IBox<int>
{
    private int _sum;

    public int Count() => _sum;

    public void Put(int value) { _sum += value; }
}

sealed class Keeper<T>
    where T : IShape
{
    private List<T> _items = new List<T>();

    public void Add(T item) { _items.Add(item); }

    public int Total()
    {
        int total = 0;
        foreach (T item in _items)
        {
            total += item.Area();
        }

        return total;
    }
}

static class Program
{
    static int Lend<T>(in T s)
        where T : IShape => s.Area();

    static int Give<T>(T s)
        where T : IShape
    {
        return s.Area();
    }

    // The generic code puts its own class behind the interface.
    static IBox<T> Make<T>(T value, bool isOne)
    {
        if (isOne)
        {
            return new One<T>(value);
        }

        var many = new Many<T>();
        many.Put(value);
        return many;
    }

    static Option<IShape> Maybe(int n)
    {
        if (n == 0)
        {
            return new None();
        }

        IShape s = new Square { A = n };
        return new Some<IShape>(s);
    }

    static Result<IShape, string> Try(int n)
    {
        if (n == 0)
        {
            return new Err<string>("zero");
        }

        return new Ok<IShape>(new Rect { W = n });
    }

    static void Main()
    {
        IShape s = new Rect();
        Console.WriteLine($"{Lend(in s)} {Give(new Square())}");
        Console.WriteLine(Give(s));

        var keeper = new Keeper<IShape>();
        keeper.Add(new Square());
        keeper.Add(new Rect());
        var hidden = new Many<string>();
        hidden.Put("a");
        keeper.Add(hidden);
        Console.WriteLine(keeper.Total());

        IBox<int> numbers = Make(4, true);
        numbers.Put(5);
        Console.WriteLine($"{numbers.Count()} {numbers is One<int>} {numbers is Numbers}");
        numbers = new Numbers();
        numbers.Put(40);
        numbers.Put(2);
        Console.WriteLine($"{numbers.Count()} {numbers is One<int>} {numbers is Numbers}");
        IBox<string> texts = Make("a" + 1, false);
        texts.Put("b" + 2);
        Console.WriteLine($"{texts.Count()} {texts is Many<string>}");
        IBox<IShape> shapes = Make((IShape)new Square(), false);
        shapes.Put(new Rect());
        Console.WriteLine(shapes.Count());

        for (int i = 0; i < 3; i++)
        {
            var option = Maybe(i);
            Console.WriteLine(option is Some<IShape> some ? some.Value.Area() : -1);
            var result = Try(i);
            if (result is Ok<IShape> ok)
            {
                Console.WriteLine(ok.Value is Rect rect ? rect.W : -2);
            }
            else
            {
                Console.WriteLine(result.UnwrapErr());
            }
        }

        IShape taken = Maybe(9).Unwrap();
        Console.WriteLine(taken.Area());
    }
}
