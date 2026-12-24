static class Program
{
    static string Other(ref string s) { s = "zz"; return "a1"; }

    static int Main()
    {
        int one = 1;
        string a = "a" + one, b = "a" + one, c = "a" + 2, longer = a + "x";
        System.Console.WriteLine($"{a == b}{a != b}{a == c}{a == longer}{longer == a}{a == "a1"}{"a1" == a}");
        System.Console.WriteLine($"{a.Equals(b)}{a.Equals(c)}{string.Equals(a, b)}{string.Equals(a, longer)}{"a1".Equals(a)}");
        System.Console.WriteLine($"{a.Substring(2) == ""}{a.Substring(2) == string.Empty}{string.Empty.Length}{string.Concat(a, b) == a + b}");
        System.Console.WriteLine(string.Concat(a, b, c) + string.Concat(a, "-", b, "-") + string.Concat(str1: a, str0: c));
        System.Console.WriteLine($"{a == Other(ref a)}{a}");
        a = "a" + one;
        System.Console.WriteLine($"{a.Equals(Other(ref a))}{a}");
        return a + b == "zza1" ? 5 : 6;
    }
}
