sealed class Label
{
    public int Value;
    public string Text;
    public Label(bool known)
    {
        if (known) { Text = "known"; } else { Value = 1; }
    }
}
static class Program { static int Main() { return new Label(true).Text.Length; } }
