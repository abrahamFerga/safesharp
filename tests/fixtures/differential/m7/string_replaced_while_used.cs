static class Program
{
    static int Replace(ref string s, int index) { s = "none" + index; return index; }

    static int Main()
    {
        int n = 1;
        string s = "abc" + n;
        System.Console.WriteLine(s[Replace(ref s, 2)] + s);
        foreach (char c in s)
        {
            s = "no" + c;
            System.Console.Write(c);
        }

        System.Console.WriteLine(s);
        foreach (char c in s + n)
        {
            System.Console.Write(c + "-");
        }

        System.Console.WriteLine();
        System.Console.WriteLine((s + n)[1] + (s + n).Length);
        return (s = "x" + n) == "x1" ? s.Length : 0;
    }
}
