static class Program
{
    static int Main()
    {
        int n = 1;
        string s = "a" + n;
        var b = new System.Text.StringBuilder(s);
        string? m = n > 5 ? s : null;
        b.Append($"{m.Length}");
        return s.Length;
    }
}
