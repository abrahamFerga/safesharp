sealed class Label
{
    public string Text;
    public Label(string text)
    {
        int length = Text.Length;
        Text = text;
    }
}
static class Program { static int Main() { return new Label("a").Text.Length; } }
