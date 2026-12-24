using System;

static class Program
{
    static string? Make(int i) => i == 0 ? null : i == 1 ? "" : "a" + i;

    static int Kind(string? s)
    {
        switch (s)
        {
            case "": return 1;
            case null: return 2;
            case "a2": return 3;
            default: return 4;
        }
    }

    static int Known(string? s)
    {
        switch (s) { case "a3": return s!.Length; }
        switch (s + "x") { case "x": return 5; default: break; }
        return 6;
    }

    static int Never(string s) { switch (s) { case null: return 7; case "a2": return 8; default: return 9; } }

    static int Main()
    {
        for (int i = 0; i < 4; i++) { Console.WriteLine($"{Kind(Make(i))}{Known(Make(i))}{Never(Make(i) ?? "")}"); }
        switch ((string?)null) { case null: return 1; default: return 2; }
    }
}
