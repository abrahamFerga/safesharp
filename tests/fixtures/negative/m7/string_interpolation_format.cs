static class Program
{
    static int Main()
    {
        int n = 1;
        string s = "a" + n;
        s = $"{n:X4}";
        return s.Length;
    }
}
