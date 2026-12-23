static class Program
{
    static void Use<T>(T value, out T? result) { result = value; }

    static int Main()
    {
        return 0;
    }
}
