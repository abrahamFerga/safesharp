using System.Collections.Generic;
using System.Diagnostics.Contracts;

interface IShape
{
    [Pure]
    int Area();

    void Grow(int by);
}

sealed class Square : IShape
{
    public int A = 2;

    public int Area() => A * A;

    public void Grow(int by) { A += by; }
}

sealed class Rect : IShape
{
    public int W = 3;

    public int Area() => W;

    public void Grow(int by) { W += by; }
}

static class Program
{
    static void Take(IShape s) { }

    static void F()
    {
        IShape shape = new Square();
        for (int i = 0; i < 2; i++)
        {
            Take(shape);
        }
    }

    static void Main() { }
}
