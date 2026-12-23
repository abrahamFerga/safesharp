static class Program
{
    static void Drop<T>(T value) { }
    static void Use<T>(T value)
    {
        if (value == null)
        {
            Drop(value);
            Drop(value);
        }
    }

    static int Main()
    {
        Use(1);
        return 0;
    }
}
