interface IShape
{
    int Area();
}

sealed class Square : IShape
{
    int IShape.Area() => 4;
}

static class Program
{
    static int Main() => 0;
}
