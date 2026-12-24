static class Program
{
    static int Main()
    {
        int n = 1;
        string s = "a" + n;
        System.Text.StringBuilder? b = n > 5 ? new System.Text.StringBuilder() : null;
        b.Append($"{n}");
        return s.Length;
    }
}
