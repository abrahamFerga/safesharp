static class Program
{
    static int Say(int n) { System.Console.Write("say" + n + " "); return n; }

    static int Main()
    {
        string s = "abc" + Say(1);
        var b = new System.Text.StringBuilder(s);
        b.Append($"x{Say(2)}{s[Say(9)]}{Say(3)}");
        return s.Length;
    }
}
