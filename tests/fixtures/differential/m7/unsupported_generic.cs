static class Program
{
    static int F<T>(int x) { return x; }
    static int Main()
    {
        return F<int>(42);
    }
}
