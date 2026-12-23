static class Program
{
    static T Same<T>(T value) => value;

    static int Main()
    {
        Same("a");
        return 0;
    }
}
