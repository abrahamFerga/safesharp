struct Point
{
    public double X;
}

static class Program
{
    static int Main() => new Point() is { X: > 1.0 } ? 1 : 0;
}
