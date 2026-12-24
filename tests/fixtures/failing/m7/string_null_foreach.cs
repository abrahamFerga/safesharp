static class Program
{
    static int Say(int n) { System.Console.Write("say" + n); return n; }

    static string Text() { System.Console.Write("text"); return "t"; }

    static string? Make(int n) => n == 0 ? null : "made";

    static int Main()
    {
        string? s = Make(0);
        foreach (char c in s!) { System.Console.Write(c); }
        return 1;
    }
}
