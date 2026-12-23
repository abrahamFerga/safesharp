static class Program
{
    static int Use<T>(T value) => value!.GetHashCode();

    static int Main()
    {
        Use(1);
        return 0;
    }
}
