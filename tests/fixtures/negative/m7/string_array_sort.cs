static class Program
{
    static int Main()
    {
        int n = 1;
        string s = "a" + n;
        string[] l = { s, s };
        System.Array.Sort(l);
        return s.Length;
    }
}
