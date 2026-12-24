interface IShape
{
    int Area();
}

interface ICircle : IShape
{
    int Radius();
}

static class Program
{
    static int Main() => 0;
}
