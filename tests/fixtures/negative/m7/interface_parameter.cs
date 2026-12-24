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
    static int Area(IShape shape) => shape.Area();

    static int Main() => Area(new Square());
}
