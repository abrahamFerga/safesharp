static class Program
{
    static int Main()
    {
        int x = 5;
        switch (x)
        {
            case 5 when x > 2: return 1;
            default: return 0;
        }
    }
}
