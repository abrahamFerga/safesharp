static class Program
{
    static int Main()
    {
        int n = 1;
        string s = "a" + n;
        n = string.Concat(s, 1).Length;
        return s.Length;
    }
}
