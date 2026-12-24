sealed class Book
{
    public string Title;
    public string[] Tags;
    public string?[] Notes = new string?[2];

    public Book(string title, string[] tags)
    {
        Title = title;
        Tags = tags;
    }

    public string First => Tags[0];
}

static class Program
{
    static int At(int i) { System.Console.Write("[" + i + "]"); return i; }

    static string Text(int n) => "t" + n;

    static string Join(in string[] parts, string separator)
    {
        string all = "";
        for (int i = 0; i < parts.Length; i++)
        {
            all += i == 0 ? parts[i] : separator + parts[i];
        }

        return all;
    }

    static string[] Make(int n) => new string[] { Text(n), "literal", Text(n) + Text(n + 1) };

    static string?[] Split(string s, char separator)
    {
        int count = 1;
        foreach (char c in s)
        {
            if (c == separator) { count++; }
        }

        var parts = new string?[count];
        int part = 0, start = 0;
        for (int i = 0; i <= s.Length; i++)
        {
            if (i == s.Length || s[i] == separator)
            {
                parts[part++] = s.Substring(start, i - start);
                start = i + 1;
            }
        }

        return parts;
    }

    static void Change(ref string s, string by) { string old = s; s = by + old; }

    static void Fill(out string? s, int n) { s = n > 0 ? Text(n) : null; }

    static int Main()
    {
        string[] days = { "Mon", "Tue", Text(3) };
        System.Console.WriteLine(Join(in days, ", "));
        string kept = days[2];
        days[2] = days[0];
        days[0] = Text(9);
        days[1] = days[1];
        System.Console.WriteLine(Join(in days, ", ") + " " + kept);

        // The index is evaluated once, before the value.
        days[At(1)] += days[At(0)] + At(2);
        System.Console.WriteLine(days[1]);
        System.Console.WriteLine(days[At(2)] = days[At(1)] + "!");
        string by = days[1];
        Change(ref days[0], by);
        Change(ref days[0], by);
        System.Console.WriteLine(days[0]);

        string?[] parts = Split("a,bc,,d", ',');
        foreach (var p in parts)
        {
            System.Console.Write("<" + p + ">");
        }

        System.Console.WriteLine(parts[2] == "" ? " empty" : " other");
        parts[1] = null;
        parts[3] = parts[0];
        Fill(out parts[0], 0);
        Fill(out parts[2], 7);
        foreach (string? p in parts)
        {
            System.Console.Write(p ?? "null");
            System.Console.Write(p == null ? 0 : p.Length);
        }

        System.Console.WriteLine();
        if (parts[2] != null)
        {
            System.Console.WriteLine(parts[2] + parts[2]!.Length);
        }

        var book = new Book("T" + At(4), Make(5));
        book.Notes[1] = book.Title + book.First;
        book.Tags[2] = book.Notes[1] ?? "none";
        System.Console.WriteLine(Join(in book.Tags, "|") + (book.Notes[0] is null));
        book.Tags = new[] { "only", book.Tags[0] };
        System.Console.WriteLine(Join(in book.Tags, "|"));

        string[] none = new string[0];
        System.Console.WriteLine(none.Length + Join(in none, "-") + new string[] { }.Length);

        string[]?[] table = new string[]?[3];
        table[0] = Make(1);
        table[2] = new[] { Text(2) };
        foreach (var row in table)
        {
            System.Console.Write(row == null ? "none;" : row[0] + row.Length + ";");
        }

        System.Console.WriteLine();
        var lists = new System.Collections.Generic.List<string[]>();
        lists.Add(days);
        lists.Add(new[] { "x", Text(8) });
        System.Console.WriteLine(lists[1][1] + lists[0].Length);

        int calls = 0;
        for (int i = 0; i < 100; i++)
        {
            string[] round = { Text(i), i % 2 == 0 ? "even" : Text(-i) };
            calls += round[1].Length;
        }

        foreach (string d in new string[] { "in", Text(6) })
        {
            if (d.Length == 2 && d[0] == 't') { break; }
            System.Console.Write(d);
        }

        System.Console.WriteLine(calls);
        string?[] mixed = { null, "a", Text(1) };
        return mixed.Length + (mixed[0] ?? "four").Length;
    }
}
