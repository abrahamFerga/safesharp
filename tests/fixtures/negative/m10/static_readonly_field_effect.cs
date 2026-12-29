struct Point
{
    public int X = Program.Say(3);

    public Point(int y)
    {
    }
}

static class Program
{
    static readonly Point Start = new Point(1);

    public static int Say(int value)
    {
        System.Console.WriteLine(value);
        return value;
    }

    static int Main() => Start.X + Start.X;
}
