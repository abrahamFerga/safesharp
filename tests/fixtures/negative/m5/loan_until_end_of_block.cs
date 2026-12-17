static class Program
{
    static int Main()
    {
        int x = 1;
        ref int r = ref x;
        r = 2;
        return x;
    }
}
