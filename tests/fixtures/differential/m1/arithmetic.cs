static class Program
{
    static int Neg(int x) { return -x; }
    static int Main()
    {
        int a = 7;
        int b = -3;
        if (a + b != 4) return 1;
        if (a - b != 10) return 2;
        if (a * b != -21) return 3;
        if (Neg(b) != 3) return 4;
        if (a - b - 1 != 9) return 5;
        if (a - (b - 1) != 11) return 6;
        if (a + b * 2 != 1) return 7;
        if ((a + b) * 2 != 8) return 8;
        if (0x10 + 0b11 + 1_000 != 1019) return 9;
        if (- - a != 7) return 10;
        return 0;
    }
}
