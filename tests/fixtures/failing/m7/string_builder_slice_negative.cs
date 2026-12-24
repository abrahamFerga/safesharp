static class Program
{
    static int Say(int n) { System.Console.Write("say" + n + " "); return n; }

    static int Main()
    {
        string s = "abc" + Say(1);
        var b = new System.Text.StringBuilder(s);
        s = b.ToString(Say(-1), Say(1));
        return s.Length;
    }
}
