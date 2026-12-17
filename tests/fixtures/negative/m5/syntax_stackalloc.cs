static class Program
{
    static int Main()
    {
        System.Span<int> s = stackalloc int[2];
        return s[0];
    }
}
