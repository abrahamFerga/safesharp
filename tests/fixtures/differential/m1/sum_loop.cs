static class Program
{
    static int Sum(int n)
    {
        int x = 0;
        while (n > 0) { x = x + n; n = n - 1; }
        return x;
    }
    static int Main() { return Sum(10); }
}
