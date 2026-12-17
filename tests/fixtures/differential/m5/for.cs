static class Program
{
    // no helpers
    static int Main()
    {
        int x = 0;
        for (int i = 0; i < 3; i = i + 1) { x = x + i; }
        return x;
    }
}
