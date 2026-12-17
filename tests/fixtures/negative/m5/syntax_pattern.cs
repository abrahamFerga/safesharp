static class Program
{
    static int Main()
    {
        int x = 5;
        return x is > 3 and < 8 ? 1 : 0;
    }
}
