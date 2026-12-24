static class Program
{
    static int Main()
    {
        int n = 1;
        string s = "a" + n;
        string[] l = { s, null! };
        return s.Length;
    }
}
