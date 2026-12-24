using System.Diagnostics.Contracts;

interface IShape
{
    [Pure] int Area();
}

sealed class Square : IShape
{
    private int _calls;

    public int Area() => ++_calls;
}

static class Program
{
    static int Main() => 0;
}
