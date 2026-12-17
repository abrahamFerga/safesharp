static class Program
{
    static int Count(int rows, int cols)
    {
        int n = 0;
        int r = 0;
        while (r < rows)
        {
            int c = 0;
            while (c < cols)
            {
                int step;
                if (c == r) step = 10; else step = 1;
                n = n + step;
                c = c + 1;
            }
            r = r + 1;
        }
        return n;
    }
    static int FirstSquareAbove(int limit)
    {
        int i = 0;
        while (true)
        {
            if (i * i > limit) return i;
            i = i + 1;
        }
    }
    static int Main()
    {
        if (Count(0, 5) != 0) return 1;
        if (Count(3, 4) != 39) return 2;
        if (FirstSquareAbove(99) != 10) return 3;
        while (false) { return 4; }
        return 0;
    }
}
