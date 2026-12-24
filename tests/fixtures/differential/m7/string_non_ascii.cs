static class Program
{
    static int Main()
    {
        char high = (char)0xD83D, low = (char)0xDE00, e = (char)233, last = (char)65535;
        string s = "a" + high + low + e + last;
        System.Console.WriteLine($"{s.Length} {(int)s[1]} {(int)s[2]} {(int)s[3]} {(int)s[4]}");
        string half = s.Substring(1, 1);
        System.Console.WriteLine($"{half == "" + high}{half == s.Substring(2, 1)}{half.Length}");
        System.Console.WriteLine(s.Substring(0, 1));
        return s == new string(new char[] { 'a', high, low, e, last }) ? 0 : 1;
    }
}
