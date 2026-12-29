static class Program
{
    static int Main()
    {
        System.Func<int, int> f = delegate (int x) { return x + 1; };
        return 0;
    }
}
