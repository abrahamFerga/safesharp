static class Program
{
    static int Main()
    {
        int n = 1;
        string s = "a" + n;
        s = s + 1.5;
        return s.Length;
    }
}
