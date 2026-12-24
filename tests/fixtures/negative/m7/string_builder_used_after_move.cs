static class Program
{
    static int Main()
    {
        int n = 1;
        string s = "a" + n;
        var b = new System.Text.StringBuilder(s);
        var c = b;
        c.Append(1);
        s = b.ToString();
        return s.Length;
    }
}
