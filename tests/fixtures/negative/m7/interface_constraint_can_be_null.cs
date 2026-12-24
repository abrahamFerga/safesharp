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
    static int Area<T>(in T shape)
        where T : IShape? => 0;

    static int Main() => 0;
}
