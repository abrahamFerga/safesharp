static class Program
{
    static int Main()
    {
        int n = 1;
        string s = "a" + n;
        n = string.Compare(s, "b");
        return s.Length;
    }
}
