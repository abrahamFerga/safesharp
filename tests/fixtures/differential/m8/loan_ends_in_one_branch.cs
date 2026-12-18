static class Program
{
    static int Five() => 5;

    static int Main()
    {
        int x = 1;
        int y = Five();
        ref int r = ref x;
        if (y > 3)
        {
            r = 2;
            x = x + 10;
        }
        else
        {
            r = 4;
        }

        return x + y;
    }
}
