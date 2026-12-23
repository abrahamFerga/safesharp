static class Program
{
    static void Drop<T>(T value) { }
    static void Use<T>(T value, bool first)
    {
        if (first)
        {
            Drop(value);
        }

        Drop(value);
    }

    static int Main()
    {
        Use(1, true);
        return 0;
    }
}
