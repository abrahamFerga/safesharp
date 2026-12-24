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
    static int Main()
    {
        var s = new Square();
        return s is IShape ? 1 : 0;
    }
}
