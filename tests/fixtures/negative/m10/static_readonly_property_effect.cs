struct Inner
{
    public int X { get; set; } = Program.Say(3);

    public Inner(int y)
    {
    }
}

struct Point
{
    public Inner Part = new Inner(2);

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

    static int Main() => Start.Part.X + Start.Part.X;
}
