interface IShape
{
    int Area();
}

sealed class Square : IShape
{
    public int Side = 2;

    public int Area() => Side * Side;
}

sealed class Box<T>
    where T : IShape
{
    public int Count;
}

static class Program
{
    static int Main() => new Box<Square?>().Count;
}
