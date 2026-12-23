static class Program
{
    static bool IsMissing<T>(T? value) where T : unmanaged => value == null;

    static int Main()
    {
        return IsMissing<int>(1) ? 1 : 0;
    }
}
