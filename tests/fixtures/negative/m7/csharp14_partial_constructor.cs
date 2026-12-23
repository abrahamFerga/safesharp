sealed partial class Point
{
    public int X;

    public partial Point(int x);
}

sealed partial class Point
{
    public partial Point(int x)
    {
        X = x;
    }
}

static class Program
{
    static int Main()
    {
        Point point = new Point(2);
        return point.X;
    }
}
