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
    static int F(IShape shape)
    {
        if (shape is Tree tree && tree.Left is Square square)
        {
            shape.Grow(1);
            return square.A;
        }

        return 0;
    }

    static void Main() { }
}

sealed class Tree : IShape
{
    public IShape? Left;

    public int Area() => 0;

    public void Grow(int by) { Left = null; }
}
