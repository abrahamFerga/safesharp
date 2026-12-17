public static class Program
{
    private static void Nothing() { }
    private static void Early(bool stop) { if (stop) return; Nothing(); }
    internal static int F(int x) { return x + 1; }
    public static int F(bool x) { if (x) return 20; return 30; }
    static int F(int x, int y) { return x - y; }
    public static int Main()
    {
        Nothing();
        Early(true);
        Early(false);
        F(1);
        if (F(1) != 2) return 1;
        if (F(true) != 20) return 2;
        if (F(false) != 30) return 3;
        if (F(F(9), F(F(1))) != 7) return 4;
        if (Later(4) != 16) return 5;
        return 0;
    }
    static int Later(int x) { return x * x; }
}
