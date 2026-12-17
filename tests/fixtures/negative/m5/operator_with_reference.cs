struct Q
{
    public int X;
    public static int operator +(in Q a, int b) => a.X + b;
}

static class Program
{
    static int Main() { return 0; }
}
