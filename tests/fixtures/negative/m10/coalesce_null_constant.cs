using System;
using SafeSharp;
using static H;

static class H
{
    public static void W(int v)
    {
        Console.Write(v + " ");
    }

    public static void W(string? v)
    {
        Console.Write("[" + (v ?? "null") + "] ");
    }

    public static void W(bool v)
    {
        Console.Write(v ? "T " : "F ");
    }
}

static class Program
{
    static void Main()
    {
        string s = "a";
        W(null ?? s);
        Shared<string> h = new Shared<string>("q");
        W((null ?? h).Value);
        Console.WriteLine();
    }
}
