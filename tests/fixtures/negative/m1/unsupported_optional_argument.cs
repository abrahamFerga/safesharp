static class Program
{
    static int F(int x = 42) { return x; }
    static int Main()
    {
        return F();
    }
}
