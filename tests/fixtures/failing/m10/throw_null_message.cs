using System;

static class Program
{
    static string? Find(string name)
    {
        Console.WriteLine(name);
        return name == "none" ? null : name;
    }

    static void Main()
    {
        throw new ArgumentOutOfRangeException(Find("index"), Find("none"));
    }
}
