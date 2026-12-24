static class Program
{
    static int Main()
    {
        int n = 1;
        string s = "a" + n;
        n = s.ToLower().Length;
        return s.Length;
    }
}
