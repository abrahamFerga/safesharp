static class Program
{
    static int Main()
    {
        int n = 1;
        string s = "a" + n;
        string?[] l = { s, null };
        string[] x = l!;
        s = x[0];
        return s.Length;
    }
}
