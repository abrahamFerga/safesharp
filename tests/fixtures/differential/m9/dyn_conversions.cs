using System;
using System.Collections.Generic;
using System.Diagnostics.Contracts;

interface IShape
{
    [Pure]
    int Area();

    void Grow(int by);
}

interface INamed
{
    [Pure]
    string Name();
}

// Behind two interfaces, but never the same object.
sealed class Square : IShape, INamed
{
    public int A = 2;
    public Square? Next;

    public int Area() => A * A;

    public void Grow(int by)
    {
        A += by;
        IShape me = this;
        Console.WriteLine($"grown to {me.Area()}, {Program.Read(this)}");
    }

    public string Name() => "square of " + A;
}

sealed class Rect : IShape
{
    public int W = 3;

    public int Area() => W;

    public void Grow(int by) { W += by; }
}

sealed class Store
{
    private List<Square> _squares = new List<Square>();

    public Store() { _squares.Add(new Square()); }

    // Lends a square as a shape.
    public IShape First() => _squares[0];
}

interface INode
{
    INode Following();

    [Pure]
    int Value();
}

sealed class Node : INode
{
    public int A;

    public INode Following() => new Node { A = A + 1 };

    public int Value() => A;
}

static class Program
{
    public static int Read(in IShape s) => s.Area();

    static int Both(in IShape a, int factor, in IShape b) => a.Area() * factor + b.Area();

    static void Print(in IShape? s) { Console.WriteLine(s == null ? "none" : "area " + s.Area()); }

    static string NameOf(in INamed named) => named.Name();

    static IShape? Find(int n)
    {
        Square? found = n > 0 ? null : new Square { A = 10 - n };
        return found;
    }

    static IShape Pick(bool isSquare) => isSquare ? new Square() : (IShape)new Rect();

    static void Main()
    {
        var store = new Store();
        store.First().Grow(2);
        IShape first = store.First();
        first.Grow(1);
        Console.WriteLine(Read(in first));

        var list = new List<Square>();
        list.Add(new Square());
        IShape lent = list[0];
        lent.Grow(5);
        Console.WriteLine(list[0].A);

        var array = new Square?[2];
        array[0] = new Square { A = 9 };
        Print(array[0]);
        Print(array[1]);

        Square? square = null;
        Print(square);
        square = new Square();
        Print(square);
        Console.WriteLine($"{square.A} {NameOf(square)}");
        Print(new Square { A = 1 }.Next);
        Print(new Square { A = 1 });
        Console.WriteLine(Both(square, 100, square)); // The same object twice.
        Console.WriteLine(Both(square, 100, new Rect()));

        IShape? shape = square;
        shape.Grow(1);
        INamed named = new Square { A = 77 };
        Console.WriteLine(named.Name());
        shape = Find(1);
        Print(in shape);
        shape = Find(-1);
        Print(in shape);
        Console.WriteLine(Pick(true).Area() + Pick(false).Area());

        INode node = new Node();
        for (int i = 0; i < 5; i++)
        {
            node = node.Following();
        }

        Console.WriteLine(node.Value());
    }
}
