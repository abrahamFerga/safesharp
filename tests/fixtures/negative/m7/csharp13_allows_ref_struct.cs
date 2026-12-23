static class Program
{
    static T Same<T>(T value) where T : allows ref struct
    {
        return value;
    }

    static int Main()
    {
        return Same(7);
    }
}
