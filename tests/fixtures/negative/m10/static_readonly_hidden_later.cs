struct Point
{
    public int X = Table.Last;

    public Point(int y)
    {
    }
}

static class Table
{
    public static readonly Point First = new Point(1);
    public static readonly int Last = 5;
}

static class Program
{
    static int Main() => Table.First.X;
}
