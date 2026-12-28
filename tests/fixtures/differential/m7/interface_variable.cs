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
        IShape shape = new Square();
        return shape.Area();
    }
}
