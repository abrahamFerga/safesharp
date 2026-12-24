static class Program
{
    static int Say(int n) { System.Console.Write("say" + n + " "); return n; }

    static int Main()
    {
        string s = "abc" + Say(1);
        System.Text.StringBuilder? b = null;
        b!.Append($"x{Say(2)}");
        return s.Length;
    }
}
