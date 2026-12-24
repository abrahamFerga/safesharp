sealed class Box { public int X; }

static class Program
{
    static int Main()
    {
        int n = 1;
        string s = "a" + n;
        s += new Box { X = 1 };
        return s.Length;
    }
}
