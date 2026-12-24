struct Tag
{
    public string Text { get; set; }
}

static class Program
{
    static int Main()
    {
        int n = 1;
        string s = "a" + n;
        n = new Tag().Text.Length;
        return s.Length;
    }
}
