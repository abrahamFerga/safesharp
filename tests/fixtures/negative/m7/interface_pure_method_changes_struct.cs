using System.Diagnostics.Contracts;

interface IShape
{
    [Pure] int Area();
}

struct Square : IShape
{
    public int Calls;

    public int Area() => ++Calls;
}

static class Program
{
    static int Main() => 0;
}
