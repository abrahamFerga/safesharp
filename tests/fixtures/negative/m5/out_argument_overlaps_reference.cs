static class Program
{
    static void F(ref int a, out int b) { b = 1; a = 2; }

    static int Main()
    {
        int x = 0;
        F(ref x, out x);
        return x;
    }
}
