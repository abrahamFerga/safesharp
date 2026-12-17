struct Q
{
    public int X;
    public static Q operator ++(Q q) => new Q { X = q.X + 1 };
}

static class Program
{
    static int Main() { return 0; }
}
