using System;
using System.Collections.Generic;

sealed class Line
{
    private readonly List<string> _words = new List<string>();
    private readonly string?[] _slots = new string?[3];

    public void Add(string word)
    {
        _slots[_words.Count % 3] = word;
        _words.Add(word);
    }

    public string Text => string.Join(' ', _words) + "|" + string.Join("+", _slots);

    public void Sort()
    {
        _words.Sort();
        Array.Sort(_slots);
    }

    public string[] Copy() => _words.ToArray();
}

static class Program
{
    static void Main()
    {
        int n = 1;
        var line = new Line();
        Console.WriteLine(line.Text);
        line.Add("b" + n);
        line.Add("B");
        Console.WriteLine(line.Text);
        line.Add("a" + n);
        line.Add("");
        line.Sort();
        Console.WriteLine(line.Text);
        string[] copy = line.Copy();
        line.Add("later");
        Console.WriteLine(string.Join(null, copy) + copy.Length);

        var maybe = new List<string?> { "x" + n, null, "y" };
        Console.WriteLine(string.Join(", ", maybe) + string.Concat(maybe) + string.Join(';', maybe));
        maybe.Sort();
        Console.WriteLine(string.Join(", ", maybe));
        Console.WriteLine(string.Join(", ", new string[0]) + string.Concat(new List<string>()) + ".");

        // The separator can come from the same array.
        string[] own = { "-" + n, "+", "*" };
        Console.WriteLine(string.Join(own[0], own));
        Console.WriteLine(string.Join(separator: ",", value: own));
        Console.WriteLine(string.Join(value: own, separator: ","));
    }
}
