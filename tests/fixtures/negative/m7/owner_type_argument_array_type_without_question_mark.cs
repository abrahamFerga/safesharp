static class Program
{
    static int Use<T>(in T[] values)
    {
        return values.Length;
    }

    static int Main()
    {
        var values = new int[1];
        Use<int>(in values);
        return 0;
    }
}
