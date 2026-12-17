struct Q
{
    public int X;
    public static bool operator true(Q q) => q.X != 0;
    public static bool operator false(Q q) => q.X == 0;
}

static class Program
{
    static int Main() { return 0; }
}
