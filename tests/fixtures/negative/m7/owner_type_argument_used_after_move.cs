static class Program
{
    static void Drop<T>(T value) { }
    static T Use<T>(T value)
    {
        Drop(value);
        return value;
    }

    static int Main()
    {
        Use(1);
        return 0;
    }
}
