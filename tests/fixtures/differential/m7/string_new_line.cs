using System;

static class Program
{
    static int Main()
    {
        string end = Environment.NewLine;
        string text = "a" + end + "b" + Environment.NewLine;
        Console.Write(text);
        Console.Write(Environment.NewLine);
        return text.Length - 2 * end.Length + (text[text.Length - 1] == '\n' ? 10 : 0) + (end == Environment.NewLine ? 100 : 0);
    }
}
