struct Label
{
    public string? Text;
    public void Lose() { Text = null; }
}

static class Generic
{
    public static T Same<T>(T x) => x;
}

static class Program
{
    static int Main()
    {
        int n = 1;
        string s = "a" + n;
        var l = Generic.Same(new Label());
        return s.Length;
    }
}
