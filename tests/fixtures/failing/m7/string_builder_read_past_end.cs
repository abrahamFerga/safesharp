static class Program
{
    static int Say(int n) { System.Console.Write("say" + n + " "); return n; }

    static int Main()
    {
        string s = "abc" + Say(1);
        var b = new System.Text.StringBuilder(s);
        b.Append("123456789").Remove(2, 11);
        s += b[Say(2)];
        return s.Length;
    }
}
