interface IShape
{
    int Area();
}

sealed class Square : IShape
{
    public int Side = 2;

    public int Area() => Side * Side;
}

static class Program
{
    static int Take<T>(T shape) => 1;

    static int Use<T>(T shape)
        where T : IShape
    {
        int n = Take(shape);
        return n + shape.Area();
    }

    static int Main() => 0;
}
