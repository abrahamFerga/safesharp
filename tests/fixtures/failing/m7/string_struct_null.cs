struct Label
{
    public string? Text;
    public void Lose() { Text = null; }
}

static class Program
{
    static int Say(int n) { System.Console.Write("say" + n + " "); return n; }

    static int Main()
    {
        string s = "abc" + Say(1);
        Label[] all = new Label[2];
        s = s + all[Say(1)].Text!.Length;
        return s.Length;
    }
}
