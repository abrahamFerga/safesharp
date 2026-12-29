delegate bool Parser(string text, out int value);

static class Program
{
    static int Main()
    {
        Parser parse = (text, out value) =>
        {
            value = text.Length;
            return value > 0;
        };
        return parse("five", out int result) ? result : 0;
    }
}
