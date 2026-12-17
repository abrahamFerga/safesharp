static class Program
{
    // no helpers
    static int Main()
    {
        int x = 41;
        unchecked { x = x + 1; }
        return x;
    }
}
