static class Program
{
    static int Main()
    {
        int x = 1;
        ref int r = ref x;
        x = 3;
        r = 2;
        return x;
    }
}
