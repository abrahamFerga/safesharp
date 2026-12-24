struct P { public int X; }

static class Program
{
    static int Main()
    {
        int n = 1;
        string s = "a" + n;
        s += new P { X = 1 };
        return s.Length;
    }
}
