struct Point
{
    public int X;

    public void Deconstruct(out int x, out int y)
    {
        x = X;
        y = 0;
    }
}

static class Program
{
    static int Main() => new Point() is (0, 0) ? 1 : 0;
}
