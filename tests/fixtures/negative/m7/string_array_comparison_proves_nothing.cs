static class Program
{
    static int Main()
    {
        int n = 1;
        string s = "a" + n;
        string?[] l = { s, null };
        if (l[1] != null)
        {
            s = l[1];
        }
        return s.Length;
    }
}
