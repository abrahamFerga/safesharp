static class Program
{
    static int Main()
    {
        int n = 1;
        string s = "a" + n;
        System.FormattableString f = $"{n}";
        return s.Length;
    }
}
