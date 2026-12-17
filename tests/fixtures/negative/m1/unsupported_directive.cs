static class Program
{
    // no helpers
    static int Main()
    {
        #if DEBUG
        return 1;
        #else
        return 42;
        #endif
    }
}
