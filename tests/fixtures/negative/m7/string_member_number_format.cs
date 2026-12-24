static class Program
{
    static int Main()
    {
        int n = 1;
        string s = "a" + n;
        n = n.ToString("x").Length;
        return s.Length;
    }
}
