struct Label
{
    public string? Text;
    public void Lose() { Text = null; }
}

static class Program
{
    static int Main()
    {
        int n = 1;
        string s = "a" + n;
        var l = new System.Collections.Generic.HashSet<Label>();
        return s.Length;
    }
}
