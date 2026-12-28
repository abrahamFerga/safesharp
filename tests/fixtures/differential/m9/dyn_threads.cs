using System;
using System.Collections.Generic;
using System.Diagnostics.Contracts;
using SafeSharp;

interface IShape
{
    [Pure]
    int Area();

    void Grow(int by);
}

sealed class Square : IShape
{
    private int _side;
    private string _name;

    public Square(int side)
    {
        _side = side;
        _name = "square" + side;
    }

    public int Area() => _side * _side + _name.Length;

    public void Grow(int by) { _side += by; }
}

// An object with a lock, behind the interface.
sealed class Counted : IShape
{
    private Locked<int> _reads = new Locked<int>(0);

    public int Area()
    {
        var add = new AddOne();
        _reads.Change(ref add);
        return 1;
    }

    public void Grow(int by) { }

    public int Reads()
    {
        var read = new AddOne();
        _reads.Change(ref read);
        return read.Before;
    }
}

struct AddOne : IChange<int>
{
    public int Before;

    public void Change(ref int value)
    {
        Before = value;
        value++;
    }
}

// Every thread reads the same objects.
struct Reader : IWork<List<IShape>>
{
    public void Run(int thread, in List<IShape> shared)
    {
        int sum = 0;
        for (int i = 0; i < 1000; i++)
        {
            foreach (IShape shape in shared)
            {
                sum += shape.Area();
            }
        }

        if (sum != 1000 * ((4 + 7) + (9 + 7) + 1))
        {
            Console.WriteLine("wrong");
        }
    }
}

struct Growth : IChange<IShape>
{
    public int By;
    public int Area;

    public void Change(ref IShape value)
    {
        value.Grow(By);
        Area = value.Area();
        if (Area > 100_000)
        {
            value = new Square(0);
        }
    }
}

struct Changer : IWork<Locked<IShape>>
{
    public void Run(int thread, in Locked<IShape> shared)
    {
        for (int i = 0; i < 100; i++)
        {
            var growth = new Growth { By = 1 };
            shared.Change(ref growth);
        }
    }
}

static class Program
{
    static void Main()
    {
        var shapes = new List<IShape>();
        shapes.Add(new Square(2));
        shapes.Add(new Square(3));
        shapes.Add(new Counted());
        var reader = new Reader();
        Threads.Run(4, in reader, in shapes);
        if (shapes[2] is Counted counted)
        {
            Console.WriteLine(counted.Reads());
        }

        IShape start = new Square(0);
        var content = new Locked<IShape>(start);
        var changer = new Changer();
        Threads.Run(3, in changer, in content);
        var last = new Growth();
        content.Change(ref last);
        Console.WriteLine(last.Area);
    }
}
