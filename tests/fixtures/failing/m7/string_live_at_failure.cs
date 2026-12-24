static class Program
{
    static int Say(int n) { System.Console.Write("say" + n + " "); return n; }

    static int Main()
    {
        string s = "abc" + Say(1);
        string t = s + s;
        int[] none = new int[0];
        s = t + none[Say(0)] + t;
        return s.Length;
    }
}
