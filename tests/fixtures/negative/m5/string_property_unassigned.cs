sealed class Label
{
    public string Text { get; }
    public int Value;
    public Label() { Value = 1; }
}
static class Program { static int Main() { return new Label().Value; } }
