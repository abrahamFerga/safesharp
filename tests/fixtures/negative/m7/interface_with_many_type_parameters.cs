interface IShape
{
    int Area();
}

sealed class Square<A, B, C, D, E, F, G> : IShape
{
    public int Area() => 1;
}

static class Program
{
    static int Main() => 0;
}
