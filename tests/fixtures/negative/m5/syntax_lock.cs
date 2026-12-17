static class Program
{
    static int Main()
    {
        lock ("x") { return 1; }
    }
}
