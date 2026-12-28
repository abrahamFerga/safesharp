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
    static bool Is<T>(T a)
        where T : System.IComparable<int> => a.CompareTo(2) < 0;

    static int Main() => Is(1) ? 1 : 0;
}
