static class Program
{
    static int Say(int n) { System.Console.Write("say" + n + " "); return n; }

    static int Main()
    {
        string s = "abc" + Say(1);
        var c = new System.Text.StringBuilder(Say(-1));
        s += c.Length;
        return s.Length;
    }
}
