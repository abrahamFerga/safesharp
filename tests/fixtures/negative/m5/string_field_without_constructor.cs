sealed class Label { public string Text; }
static class Program { static int Main() { return new Label { Text = "a" }.Text.Length; } }
