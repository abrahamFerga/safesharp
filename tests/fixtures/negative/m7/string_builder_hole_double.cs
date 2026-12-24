static class Program
{
    static int Main()
    {
        int n = 1;
        string s = "a" + n;
        var b = new System.Text.StringBuilder(s);
        b.Append($"x{1.5}");
        return s.Length;
    }
}
