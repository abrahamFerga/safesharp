static class Lost
{
    public static void Lose(ref string? s) { s = null; }
}

static class Program
{
    static int Main()
    {
        int n = 1;
        string s = "a" + n;
        string[] l = { s, s };
        Lost.Lose(ref l[0]);
        return s.Length;
    }
}
