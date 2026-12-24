static class Program
{
    static int Main()
    {
        int n = 1;
        string s = "a" + n;
        string[] l = { s, s };
        string?[] x = l;
        x[0] = null;
        return s.Length;
    }
}
