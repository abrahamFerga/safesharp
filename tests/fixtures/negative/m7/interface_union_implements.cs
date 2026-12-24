interface IShape
{
    int Area();
}

union Shape(int, bool) : IShape
{
    public int Area() => 1;
}

static class Program
{
    static int Main() => 0;
}
