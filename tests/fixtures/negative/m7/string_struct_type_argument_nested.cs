struct Label
{
    public string? Text;
    public void Lose() { Text = null; }
}

struct Inner { public Label In; }

sealed class Outer { }

static class Program
{
    static int Main()
    {
        int n = 1;
        string s = "a" + n;
        Outer?[] l = new Outer?[1];
        var x = new System.Collections.Generic.Dictionary<int, Inner>();
        return s.Length;
    }
}
