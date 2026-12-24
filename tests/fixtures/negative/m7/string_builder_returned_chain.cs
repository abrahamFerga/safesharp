static class Maker
{
    public static System.Text.StringBuilder Make()
    {
        return new System.Text.StringBuilder().Append(1);
    }
}

static class Program
{
    static int Main()
    {
        int n = 1;
        string s = "a" + n;
        s = Maker.Make().ToString();
        return s.Length;
    }
}
