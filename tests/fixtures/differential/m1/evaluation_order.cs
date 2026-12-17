static class Program
{
    static int Pack(int a, int b, int c) { return a * 100 + b * 10 + c; }
    static int Main()
    {
        int x = 1;
        if (x + (x = 5) != 6) return 1;
        if (x != 5) return 2;
        if ((x = 2) + x != 4) return 3;
        x = 1;
        if (Pack(x, x = x + 1, x) != 122) return 4;
        x = 1;
        if (Pack(x = x + 1, x, x = x + 1) != 223) return 5;
        int a;
        int b;
        a = b = 9;
        if (a * 10 + b != 99) return 6;
        x = 3;
        x = x + (x = x * 2) * x;
        if (x != 39) return 7;
        return 0;
    }
}
