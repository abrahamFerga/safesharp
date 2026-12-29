using System;

static class Program
{
    static ReadOnlySpan<char> Trim(ReadOnlySpan<char> s)
    {
        while (s.Length > 0 && s[0] == ' ')
        {
            s = s.Slice(1);
        }

        while (s.Length > 0 && s[s.Length - 1] == ' ')
        {
            s = s.Slice(0, s.Length - 1);
        }

        return s;
    }

    static int Number(ReadOnlySpan<char> s)
    {
        int n = 0;
        foreach (char c in s)
        {
            n = n * 10 + (c - '0');
        }

        return n;
    }

    static ReadOnlySpan<char> Word(ReadOnlySpan<char> text, int index)
    {
        ReadOnlySpan<char> rest = text;
        while (index > 0)
        {
            rest = rest.Slice(rest.IndexOf(' ') + 1);
            index--;
        }

        int end = rest.IndexOf(' ');
        return end < 0 ? rest : rest.Slice(0, end);
    }

    static ReadOnlySpan<char> Name(int n) => n == 0 ? "zero" : n == 1 ? "one" : "many";

    static int Main()
    {
        string t = "  12 345 6  ";
        Console.WriteLine($"[{Trim(t).ToString()}]");
        string trimmed = new string(Trim(t));
        Console.WriteLine(Number(Word(trimmed, 1)) + Number(Word(trimmed, 2)));
        Console.WriteLine(Name(0).ToString() + Name(1).ToString() + Name(7).ToString());
        Console.WriteLine(Name(1).SequenceEqual("one"));
        char[] chars = { 'a', 'b', 'c' };
        Span<char> span = chars;
        "xy".AsSpan().CopyTo(span);
        Console.WriteLine(span.ToString());
        Console.WriteLine(new string(chars.AsSpan(1)));
        ReadOnlySpan<byte> bytes = "aé€"u8;
        Console.WriteLine(bytes.Length);
        foreach (byte b in bytes)
        {
            Console.Write((int)b);
            Console.Write(' ');
        }

        Console.WriteLine();
        string made = "a" + trimmed;
        Console.WriteLine(made.AsSpan(1, 2).ToString() + "!");
        string[] names = { "x", made, "z" };
        Span<string> all = names;
        all[0] = all[1] + "+";
        string kept = all[0];
        all[0] = "other";
        Console.WriteLine(kept + names[0]);
        ReadOnlySpan<string> shown = names.AsSpan(1);
        foreach (string name in shown)
        {
            Console.WriteLine(name);
        }

        ReadOnlySpan<string> constant = ["p", "q"];
        Console.WriteLine(constant[1] + constant.IndexOf("q").ToString());
        Span<string> fresh = [made, "k"];
        fresh.Fill("f" + made);
        Console.WriteLine(fresh[1]);
        string?[] some = new string?[2];
        some.AsSpan(1).Fill("filled");
        Console.WriteLine(some[0] ?? "none");
        Console.WriteLine(some[1] ?? "none");
        some.AsSpan().Clear();
        Console.WriteLine(some[1] ?? "none");
        return 0;
    }
}
