static class Program
{
    static int Classify(int x)
    {
        int r;
        if (x < 0)
        {
            if (x < -100) r = 1; else r = 2;
        }
        else if (x == 0)
        {
            r = 3;
        }
        else
        {
            r = 4;
            if (x > 100) { r = 5; }
        }
        return r;
    }
    static int Main()
    {
        if (Classify(-101) != 1) return 1;
        if (Classify(-100) != 2) return 2;
        if (Classify(0) != 3) return 3;
        if (Classify(100) != 4) return 4;
        if (Classify(101) != 5) return 5;
        return 0;
    }
}
