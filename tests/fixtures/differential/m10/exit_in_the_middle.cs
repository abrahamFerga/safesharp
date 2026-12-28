using System;
using System.Collections.Generic;

static class Program
{
    static int Stop(List<string> texts)
    {
        foreach (string text in texts)
        {
            Console.Write(text);
            if (text.Length == 2)
            {
                Environment.Exit(texts.Count + 40);
            }
        }

        return 1;
    }

    static int Main()
    {
        Environment.Exit(Stop(new List<string> { "a", "b" + Environment.NewLine.Length / Environment.NewLine.Length, "c" }));
        return 2;
    }
}
