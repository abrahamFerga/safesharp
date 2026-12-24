static class Program
{
    static int Main()
    {
        int n = 1;
        string s = "a" + n;
        System.Text.StringBuilder.AppendInterpolatedStringHandler h = default;
        n = 2;
        return s.Length;
    }
}
