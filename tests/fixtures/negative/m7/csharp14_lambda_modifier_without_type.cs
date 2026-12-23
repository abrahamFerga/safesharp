delegate bool Parser(string text, out int value);

static class Program
{
    static int Main()
    {
        Parser parse = (text, out value) => int.TryParse(text, out value);
        return parse("5", out int result) ? result : 0;
    }
}
