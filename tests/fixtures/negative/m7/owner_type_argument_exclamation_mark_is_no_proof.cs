static class Program
{
    static T Use<T>(T? value)
    {
        return value!;
    }

    static int Main()
    {
        Use<int>(1);
        return 0;
    }
}
