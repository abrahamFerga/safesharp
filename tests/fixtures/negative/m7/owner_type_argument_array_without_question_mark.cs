static class Program
{
    static int Use<T>(int length)
    {
        var values = new T[length];
        return values.Length;
    }

    static int Main()
    {
        Use<int>(1);
        return 0;
    }
}
