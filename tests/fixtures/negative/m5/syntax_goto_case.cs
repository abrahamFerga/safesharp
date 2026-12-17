static class Program
{
    static int Main()
    {
        int x = 5;
        switch (x)
        {
            case 5: goto default;
            default: return 0;
        }
    }
}
