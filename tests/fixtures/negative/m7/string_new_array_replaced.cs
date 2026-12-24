static class Program
{
    static int Replace(ref char[] a) { a = new char[1]; return 0; }

    static int Main()
    {
        int n = 1;
        string s = "a" + n;
        var letters = new char[3];
        s = new string(letters, Replace(ref letters), 1);
        return s.Length;
    }
}
