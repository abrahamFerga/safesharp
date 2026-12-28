struct Point
{
    public int X = Second.Value;

    public Point(int y)
    {
    }
}

static class First
{
    public static readonly Point Start = new Point(1);
}

static class Second
{
    public static readonly int Value = First.Start.X + 1;
}

static class Program
{
    static int Main() => First.Start.X + Second.Value;
}
