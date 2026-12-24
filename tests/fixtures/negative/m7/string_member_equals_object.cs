static class Program
{
    static int Main()
    {
        int n = 1;
        string s = "a" + n;
        n = (s.Equals((object)"a") ? 1 : 0);
        return s.Length;
    }
}
