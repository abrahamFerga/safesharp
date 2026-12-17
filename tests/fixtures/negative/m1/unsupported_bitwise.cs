static class Program
{
    // no helpers
    static int Main()
    {
        bool x = true;
        if (x & false) return 1;
        return 0;
    }
}
