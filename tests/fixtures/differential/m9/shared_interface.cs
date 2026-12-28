using System;
using System.Collections.Generic;
using System.Diagnostics.Contracts;
using SafeSharp;

// Objects of different classes behind one interface, with more than one owner.
interface IShape
{
    [Pure]
    int Area();

    [Pure]
    string Name();
}

sealed class Square : IShape
{
    private readonly int _side;

    public Square(int side)
    {
        _side = side;
    }

    public string Name() => "square " + _side;

    public int Area() => _side * _side;
}

// Has shares of other shapes, so a chain leads through the interface and the share.
sealed class Group : IShape
{
    private readonly List<Shared<IShape>> _parts = new List<Shared<IShape>>();

    public string Name() => "group of " + _parts.Count;

    public void Add(Shared<IShape> part)
    {
        _parts.Add(part);
    }

    public int Area()
    {
        int sum = 0;
        foreach (var part in _parts)
        {
            sum += part.Value.Area();
        }

        return sum;
    }
}

struct Entry
{
    public Shared<IShape>? Shape;
    public int Count;
}

sealed class Wrapper : IShape
{
    private readonly Entry[] _entries;

    public Wrapper(Entry[] entries)
    {
        _entries = entries;
    }

    public string Name() => "wrapper";

    public int Area() => _entries.Length;
}

sealed class Measure : IJob
{
    private readonly Shared<IShape> _shape;
    private readonly Shared<Channel<IShape>> _results;

    public Measure(Shared<IShape> shape, Shared<Channel<IShape>> results)
    {
        _shape = shape;
        _results = results;
    }

    public void Run()
    {
        _results.Value.Send(new Square(_shape.Value.Area()));
    }
}

static class Program
{
    const int Length = 5000;

    static int Main()
    {
        var square = new Shared<IShape>(new Square(3));
        var group = new Group();
        group.Add(square);
        group.Add(new Shared<IShape>(new Square(4)));
        group.Add(square);
        var all = new Shared<IShape>(group);
        Console.WriteLine($"{all.Value.Name()}: {all.Value.Area()}");
        Console.WriteLine(Describe(in all) + Describe(in square));
        var same = square;
        Console.WriteLine(same == square && same != all);
        if (all.Value is Group found)
        {
            Console.WriteLine(found.Area());
        }

        if (square.Value is not Group)
        {
            Console.WriteLine("no group");
        }

        // The object behind the interface is an owner in a lock.
        var locked = new Shared<Locked<IShape>>(new Locked<IShape>(new Square(5)));
        var grow = new Grow();
        locked.Value.Change(ref grow);
        locked.Value.Change(ref grow);
        Console.WriteLine(grow.Seen);

        var results = new Shared<Channel<IShape>>(new Channel<IShape>(1));
        using (var worker = Threads.Start(new Measure(all, results)))
        {
            if (results.Value.Receive(out IShape? result))
            {
                Console.WriteLine(result.Name());
            }
        }

        // A chain through the interface, its shares, and structs in an array.
        var chain = square;
        for (int i = 0; i < Length; i++)
        {
            if (i % 2 == 0)
            {
                var next = new Group();
                next.Add(chain);
                chain = new Shared<IShape>(next);
            }
            else
            {
                chain = new Shared<IShape>(new Wrapper(new Entry[] { new Entry { Shape = chain, Count = i }, default }));
            }
        }

        Console.WriteLine(chain.Value.Name());
        Shared<IShape>? last = chain;
        chain = square;
        last = null;
        Console.WriteLine(chain.Value.Name());
        var missing = last ?? square;
        Console.WriteLine(missing == square);
        return 0;
    }

    static string Describe(in Shared<IShape> shape) => shape.Value switch
    {
        Square square => "a square of " + square.Area() + ". ",
        Group group => group.Name() + ". ",
        _ => "something else. ",
    };
}

struct Grow : IChange<IShape>
{
    public int Seen;

    public void Change(ref IShape value)
    {
        Seen = value.Area();
        value = new Square(Seen + 1);
    }
}
