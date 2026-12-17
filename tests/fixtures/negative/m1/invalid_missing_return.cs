static class Program
{
    static int F(bool b) { if (b) return 1; }
    static int Main()
    {
        return F(true);
    }
}
