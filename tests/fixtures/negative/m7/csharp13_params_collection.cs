static class Program
{
    static int Sum(params System.ReadOnlySpan<int> values)
    {
        return values.Length;
    }

    static int Main()
    {
        return Sum(1, 2, 3);
    }
}
