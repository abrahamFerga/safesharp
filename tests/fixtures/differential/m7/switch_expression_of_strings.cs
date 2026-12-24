using System;

enum Kind { Name, Count, Both }

struct Entry { public string? Text; public int Size; }

static class Program
{
    static string Shown(Kind kind, string name, int count) => kind switch
    {
        Kind.Name => name,
        Kind.Count => $"{count}",
        Kind.Both => name + count,
        _ => "?",
    };

    static string? Known(string word) => word switch { "one" or "two" => word, "three" => null, _ => word + "?" };

    static Entry Make(int i) => i switch
    {
        < 0 => default,
        0 => new Entry { Text = "zero" },
        _ => new Entry { Text = new string('x', i), Size = i },
    };

    static int Main()
    {
        string all = "";
        for (int i = 0; i < 4; i++)
        {
            all += Shown((Kind)i, "n" + i, i) + ";";
        }

        Console.WriteLine(all);
        Console.WriteLine($"{Known("one")} {Known("two" + "")} {Known("three") ?? "null"} {Known("fo" + 'u' + "r")}");
        Console.WriteLine($"{Make(-1).Text ?? "null"} {Make(0).Text} {Make(3).Text}{Make(3).Size}");
        _ = Known(all) switch { null => "a" + all, _ => all + "b" };
        string pick = all.Length switch { > 10 => all, _ => "short" } + (all is "" ? "" : "!");
        Console.WriteLine(pick);
        return pick.Length;
    }
}
