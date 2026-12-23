static class Program
{
    static bool Use<T>(T value) => value!.ToString() == "";

    static int Main()
    {
        Use(1);
        return 0;
    }
}
