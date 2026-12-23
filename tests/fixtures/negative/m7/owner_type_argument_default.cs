static class Program
{
    static T Use<T>()
    {
        return default;
    }

    static int Main()
    {
        Use<int>();
        return 0;
    }
}
