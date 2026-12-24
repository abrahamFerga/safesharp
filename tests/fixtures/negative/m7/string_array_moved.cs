static class Program
{
    static int Main()
    {
        int n = 1;
        string s = "a" + n;
        string[] l = { s, s };
        string[] x = l;
        s = l[0] + x[0];
        return s.Length;
    }
}
