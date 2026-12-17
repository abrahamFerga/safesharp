static class Program
{
    static int Add(int a, int b) { return a + b; }
    static int Sub(int a, int b) { return a - b; }
    static int Mul(int a, int b) { return a * b; }
    static int Neg(int a) { return -a; }
    static bool IncrementIsGreater(int a) { return a + 1 > a; }
    static int Main()
    {
        int max = 2147483647;
        int min = -2147483648;
        if (Add(max, 1) != min) return 1;
        if (Sub(min, 1) != max) return 2;
        if (Mul(max, 2) != -2) return 3;
        if (Mul(min, -1) != min) return 4;
        if (Neg(min) != min) return 5;
        if (Mul(65536, 65536) != 0) return 6;
        if (Mul(46341, 46341) != -2147479015) return 7;
        if (IncrementIsGreater(max)) return 8;
        if (!IncrementIsGreater(1)) return 9;
        return 0;
    }
}
