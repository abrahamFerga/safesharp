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
    static int Area<T>(T shape)
        where T : IShape => shape.Area();

    static int Main()
    {
        Square? none = null;
        return Area<Square?>(none);
    }
}
