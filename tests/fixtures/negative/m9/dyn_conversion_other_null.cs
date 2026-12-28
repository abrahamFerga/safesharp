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
    static void F()
    {
        IBox<string> box = new Box<string?>(null);
    }

    static void Main() { }
}

interface IBox<T>
{
    void Put(T value);
}

sealed class Box<T> : IBox<T>
{
    private T _value;

    public Box(T value) { _value = value; }

    public void Put(T value) { _value = value; }
}
