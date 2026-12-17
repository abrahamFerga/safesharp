static class Program
{
    static int F(int n) { if (n == 0) return 0; return F(n - 1); }
    static int Main()
    {
        return F(5);
    }
}
