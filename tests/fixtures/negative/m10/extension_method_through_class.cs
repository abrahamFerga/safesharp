interface IShape
{
    int Area();
}

sealed class Square : IShape
{
    public int Area() => 4;
}

static class Program
{
    static int Twice(this IShape shape) => shape.Area() * 2;

    static int Main()
    {
        var square = new Square();
        return square.Twice();
    }
}
