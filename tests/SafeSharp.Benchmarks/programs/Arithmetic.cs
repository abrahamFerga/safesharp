static class Program
{
    static int Main()
    {
        int state = 1;
        int sum = 0;
        int i = 0;
        while (i < 10000000)
        {
            state = state * 1664525 + 1013904223;
            if (state > 0) { sum = sum + state; } else { sum = sum * 3 - i; }
            i = i + 1;
        }
        if (sum == 656644010) { return 42; }
        return 1;
    }
}
