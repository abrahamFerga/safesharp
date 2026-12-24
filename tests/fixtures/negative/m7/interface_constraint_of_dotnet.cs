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
    static bool Is<T>(T a, T b)
        where T : System.IComparable<T> => a.CompareTo(b) < 0;

    static int Main() => Is(1, 2) ? 1 : 0;
}
