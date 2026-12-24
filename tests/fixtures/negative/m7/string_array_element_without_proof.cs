static class Program
{
    static int Main()
    {
        int n = 1;
        string s = "a" + n;
        string?[] l = { s, null };
        s = l[n];
        return s.Length;
    }
}
