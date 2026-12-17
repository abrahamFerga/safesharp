static class Program
{
    static int Main()
    {
        System.Span<int> a = new int[2];
        foreach (ref int x in a) x = 1;
        return a[0];
    }
}
