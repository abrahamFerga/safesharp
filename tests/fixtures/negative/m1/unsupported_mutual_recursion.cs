static class Program
{
    static bool Even(int n) { if (n == 0) return true; return Odd(n - 1); }
    static bool Odd(int n) { if (n == 0) return false; return Even(n - 1); }
    static int Main() { if (Even(4)) return 1; return 0; }
}
