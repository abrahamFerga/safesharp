using System;

sealed class Node
{
    public string? Name;
    public string? Label { get; set; }
    public string Both => (Name ?? "-") + (Label ?? "-");
    public Node() { }
    public Node(string? name) { Name = name; }
}

static class Program
{
    const string? Nothing = null;
    const string? Something = "const";

    static string? Find(int i) { if (i < 0) { return null; } return i == 0 ? "" : "n" + i; }

    static int Length(string s) => s.Length;

    static int Optional(string? s = null, string t = "t") => s == null ? t.Length : s.Length + 10;

    static string Say(string s) { Console.Write("<" + s + ">"); return s; }

    static void Clear(ref string? s) { s = null; }

    static string Tests(in string? s)
    {
        string result = "";
        if (s == null) { result += "a"; }
        if (null != s) { result += "b" + s.Length; }
        if (s is null) { result += "c"; }
        if (s is not null) { result += "d" + Length(s); }
        if (string.IsNullOrEmpty(s)) { result += "e"; } else { result += "f" + s[0]; }
        if (!string.IsNullOrEmpty(s) && s.Length > 1) { result += "g" + s.Substring(1); }
        return result;
    }

    static int Main()
    {
        string? none = null;
        string? empty = Find(0);
        string? some = Find(12);
        Console.WriteLine(Tests(in none) + "|" + Tests(in empty) + "|" + Tests(in some));

        // null is an empty text, but not equal to one.
        Console.WriteLine("[" + none + some + none + "]" + null + $"{none}{some}{null}");
        Console.WriteLine(none);
        Console.WriteLine($"{none == empty}{none == null}{empty == ""}{none != some}{string.Equals(none, null)}{string.Equals("", none)}{"".Equals(none)}{"n12".Equals(some)}");
        Console.WriteLine(string.Concat(none, some) + string.Concat(none, none, none).Length);
        none += null;
        Console.WriteLine($"{none == null}{none.Length}");
        none += "x" + 1;
        Console.WriteLine(none + none.Length);
        none = null;

        // The right side only runs for null.
        Console.WriteLine((none ?? Say("right")) + (some ?? Say("wrong")) + (none ?? Find(-1) ?? "last") + (none ?? none ?? some));
        string? still = none ?? Find(-1);
        Console.WriteLine($"{still == null}{Nothing == null}{Something}{Nothing ?? "n"}{Something ?? "n"}");

        // A copy keeps the proof, and what it was made of can change.
        string? copy = some;
        if (copy != null)
        {
            some = null;
            Console.WriteLine($"{Length(copy)}{copy}{some}");
            string proven = copy;
            copy = null;
            Console.WriteLine(proven);
        }

        // An assigned value and a use with '!' are proofs.
        copy = "new";
        Console.WriteLine(copy.Length + copy.ToString());
        string? given = Find(3);
        Console.WriteLine($"{given!.Length}{given[1]}{Length(given)}");
        string? cut = Find(456);
        Console.WriteLine(cut!.Substring(1, 2) + cut!.ToString() + cut!.Equals("n456"));
        string? walked = Find(78);
        foreach (char c in walked!) { Console.Write(c); Console.Write('.'); }

        Console.WriteLine($"{Optional()}{Optional("ab")}{Optional(null, "four")}{Optional(t: "", s: Find(-1))}");
        Clear(ref given);
        Console.WriteLine(given ?? "cleared");

        var node = new Node();
        Console.WriteLine($"{node.Name == null}{node.Label is null}{node.Both}");
        node = new Node(Find(9)) { Label = "l" };
        node.Label += node.Name;
        node.Name = null;
        if (node.Label != null) { Console.WriteLine(node.Label.Length + node.Both); }
        if (!string.IsNullOrEmpty(node.Label)) { Console.WriteLine(Length(node.Label)); }
        node.Name = node.Label = null;
        Console.WriteLine(node.Both);

        // In a loop, the proof is needed in every round.
        string? next = "abc";
        while (next != null) { Console.Write(next + ";"); next = next.Length > 0 ? next.Substring(1) : null; }

        var either = next == null ? "yes" : null;
        Console.WriteLine(either);
        _ = either ?? Say("no");
        string? taken = (none = "in") + none;
        Console.WriteLine(taken + ((none = null) ?? "assigned"));
        return node.Both.Length;
    }
}
