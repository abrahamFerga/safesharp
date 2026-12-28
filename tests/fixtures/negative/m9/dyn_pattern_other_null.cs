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
    static bool F()
    {
        IBox<int> box = new Box<string?>();
        return box is Box<string>;
    }

    static void Main() { }
}

interface IBox<T>
{
    [Pure]
    T Value();
}

sealed class Box<T> : IBox<int>
{
    public int Value() => 1;
}
