struct Point
{
    public int X = 1;

    public Point(int y)
    {
        X = 1 / y;
    }
}

static class Program
{
    static readonly int Zero = 0;
    static readonly Point Start = new Point(Zero);
    static readonly int Other = 5;

    static int Main() => Other;
}
