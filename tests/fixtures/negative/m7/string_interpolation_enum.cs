enum Color { Red }

static class Program
{
    static int Main()
    {
        int n = 1;
        string s = "a" + n;
        s = $"{n}{Color.Red}";
        return s.Length;
    }
}
