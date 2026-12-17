static class Program
{
    static bool Lt(int a, int b) { return a < b; }
    static bool Le(int a, int b) { return a <= b; }
    static bool Gt(int a, int b) { return a > b; }
    static bool Ge(int a, int b) { return a >= b; }
    static bool Eq(int a, int b) { return a == b; }
    static bool Ne(int a, int b) { return a != b; }
    static bool Same(bool a, bool b) { return a == b; }
    static bool Differ(bool a, bool b) { return a != b; }
    static int Main()
    {
        int min = -2147483648;
        int max = 2147483647;
        if (!Lt(min, max)) return 1;
        if (Lt(max, min)) return 2;
        if (!Lt(-1, 0)) return 3;
        if (Lt(5, 5)) return 4;
        if (!Le(5, 5)) return 5;
        if (Le(0, -1)) return 6;
        if (!Gt(0, -1)) return 7;
        if (Gt(5, 5)) return 8;
        if (!Ge(5, 5)) return 9;
        if (Ge(min, 0)) return 10;
        if (!Eq(min, min)) return 11;
        if (Eq(min, max)) return 12;
        if (!Ne(1, 2)) return 13;
        if (Ne(2, 2)) return 14;
        if (!Same(true, true)) return 15;
        if (!Same(false, false)) return 16;
        if (Same(true, false)) return 17;
        if (!Differ(false, true)) return 18;
        if (Differ(true, true)) return 19;
        return 0;
    }
}
