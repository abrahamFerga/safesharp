static class Program
{
    static void Use<T>(T? a, T b)
    {
        T? c = a = b;
    }

    static int Main()
    {
        Use(1, 2);
        return 0;
    }
}
