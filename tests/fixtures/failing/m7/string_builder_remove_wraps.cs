static class Program
{
    static int Say(int n) { System.Console.Write("say" + n + " "); return n; }

    static int Main()
    {
        string s = "abc" + Say(1);
        var b = new System.Text.StringBuilder(s);
        b.Remove(Say(2147483647), Say(2147483647));
        return s.Length;
    }
}
