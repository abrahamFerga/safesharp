static class Other
{
    public static int Replace(ref System.Text.StringBuilder b) { b = new System.Text.StringBuilder(); return 1; }
}

static class Program
{
    static int Main()
    {
        int n = 1;
        string s = "a" + n;
        var b = new System.Text.StringBuilder(s);
        b.Append($"{n}x{b.Length}{Other.Replace(ref b)}");
        return s.Length;
    }
}
