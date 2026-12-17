using System;

static class Names
{
    public const string First = "abc";
    public const string Empty = "";
}

static class Program
{
    const string Second = "defgh";

    static int Main()
    {
        const string Local = "xy";
        int sum = Local.Length + Second.Length * 10 + Names.First.Length * 100 + Names.Empty.Length + "four".Length * 1000;
        char c = Local[1];
        int i = Names.First.Length - 1;
        foreach (char item in Second) sum += item;
        foreach (char item in Local) Console.Write($"{item}-");
        Console.WriteLine($"{sum} {c} {Names.First[i]} {Second[Local.Length]} {"text"[i]} {Local == "xy"} {(Local)[0]}");
        var items = new int[Local.Length];
        return items.Length;
    }
}
