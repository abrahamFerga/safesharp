using System;
using System.Collections;
using System.Collections.Generic;

internal static class Program
{
    private static void Show(IEnumerable<string> texts)
    {
        foreach (string text in texts)
        {
            Console.WriteLine(text.Length);
        }
    }

    private static void Main()
    {
        var list = new List<string?> { null };
        Show(list);
    }
}
