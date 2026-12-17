static class Program
{
    [System.Obsolete] static int F() { return 1; }
    static int Main()
    {
        return F();
    }
}
