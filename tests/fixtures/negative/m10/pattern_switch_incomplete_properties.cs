struct Point
{
    public bool IsSet;
}

static class Program
{
    static int Main() => new Point() switch
    {
        { IsSet: true } => 1,
        { IsSet: false } => 2,
    };
}
