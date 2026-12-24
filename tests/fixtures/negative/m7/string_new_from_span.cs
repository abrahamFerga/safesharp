static class Program
{
    static int Main()
    {
        int n = 1;
        string s = "a" + n;
        s = new string(System.ReadOnlySpan<char>.Empty);
        return s.Length;
    }
}
