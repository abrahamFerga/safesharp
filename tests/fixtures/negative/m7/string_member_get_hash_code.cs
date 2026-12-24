static class Program
{
    static int Main()
    {
        int n = 1;
        string s = "a" + n;
        n = s.GetHashCode();
        return s.Length;
    }
}
