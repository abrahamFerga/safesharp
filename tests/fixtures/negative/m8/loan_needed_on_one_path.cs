static class Program
{
    static int Five() => 5;

    static int Main()
    {
        int x = 1;
        int y = Five();
        ref int r = ref x;
        x = 2;
        if (y > 3)
        {
            r = 4;
        }

        return x;
    }
}
