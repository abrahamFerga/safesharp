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
        var l = new Label { Text = s };
        if (l.Text == null) { return 1; }
        s = l.Text;
        l = default;
        s = l.Text;
        return s.Length;
    }
}
