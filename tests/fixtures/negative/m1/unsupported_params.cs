static class Program
{
    static int F(params int[] x) { return 42; }
    static int Main()
    {
        return F(1, 2);
    }
}
