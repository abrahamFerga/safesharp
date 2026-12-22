static class Program
{
    static int Main()
    {
        int x = 0;
        ref int r = ref x;
        int i = 0;
        while (i < 3)
        {
            r = r + i;
            x = 10;
            i = i + 1;
        }

        return x;
    }
}
