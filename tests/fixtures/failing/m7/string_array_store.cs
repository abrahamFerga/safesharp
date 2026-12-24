static class Program
{
    static int Say(int n) { System.Console.Write("say" + n + " "); return n; }

    static int Main()
    {
        string s = "abc" + Say(1);
        string[] all = { s, s + s };
        all[Say(-1)] = s + Say(3);
        return s.Length;
    }
}
