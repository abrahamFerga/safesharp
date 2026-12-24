enum Color { Red }

static class Program
{
    static int Main()
    {
        int n = 1;
        string s = "a" + n;
        s = s + Color.Red;
        return s.Length;
    }
}
