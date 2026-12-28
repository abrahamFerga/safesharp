struct Point
{
    public bool IsSet;
    public int X;
}

static class Program
{
    static int Main() => new Point() switch
    {
        { IsSet: true } => 1,
        { X: > 0 } => 2,
    };
}
