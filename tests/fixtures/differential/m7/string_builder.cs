using System;
using System.Text;

sealed class Report
{
    private readonly StringBuilder _text = new StringBuilder();
    public StringBuilder? Notes;
    public void Add(string line, int number) { _text.Append(line).Append(": ").Append(number).AppendLine(); }
    public StringBuilder Text => _text;
    public string Finish() { string all = _text.ToString(); _text.Clear(); return all; }
}

static class Program
{
    static void Show(string title, in StringBuilder b) { Console.WriteLine(title + "[" + b.ToString() + "]" + b.Length); }

    static void Repeat(ref StringBuilder b, string s, int n) { for (int i = 0; i < n; i++) { b.Append(s); } }

    static StringBuilder Create(int n) { var b = new StringBuilder(n); b.Append('<', n); return b; }

    static int Main()
    {
        var a = new StringBuilder();
        Show("empty", in a);
        a.Append("text").Append('c').Append(true).Append(false).Append("").Append((string?)null);
        a.Append((sbyte)-128).Append((byte)255).Append((short)-32768).Append((ushort)65535);
        a.Append(-2147483648).Append(4294967295u).Append(-9223372036854775808L).Append(18446744073709551615UL).Append(0);
        Show("numbers", in a);
        a.Append('x', 3).Append('y', 0);
        a.AppendLine().AppendLine("line").AppendLine(null);
        // Lengths do not count the line end, which differs between the hosts.
        Console.WriteLine("lines[" + a.ToString() + "]" + (a.Length - 3 * Environment.NewLine.Length));

        var b = new StringBuilder("start");
        b.Insert(0, "<").Insert(6, ">").Insert(3, "-mid-").Insert(2, 'c');
        b.Insert(b.Length, '!').Insert(0, (string?)null);
        Show("insert", in b);
        b.Remove(0, 1);
        b.Remove(b.Length - 1, 1).Remove(3, 4).Remove(2, 0);
        Show("remove", in b);
        b[0] = b[b.Length - 1];
        b[1]++;
        b[2] += (char)1;
        Show("index", in b);
        Console.WriteLine(b.ToString(1, 3) + b.ToString(b.Length, 0) + b.ToString(0, b.Length));

        // What was there before does not come back.
        b.Length = 2;
        b.Length = 5;
        int zeros = 0;
        for (int i = 0; i < b.Length; i++) { if (b[i] == '\0') { zeros++; } }
        b.Length -= 3;
        b.Length++;
        b[2] = '.';
        Show("length" + zeros, in b);
        b.Clear().Append("again");
        Show("clear", in b);

        var none = new StringBuilder((string?)null);
        var small = new StringBuilder(0);
        Repeat(ref small, "abc", 40);
        small.Append(small.Length).Append(none.ToString());
        small.Append(small.ToString());
        Show("grown", in small);
        // An argument can change the object that C# has already loaded.
        none.Append(none.Append(1).Length);
        none.Append(none.Append("xyz").Append(2).ToString());
        Show("argument", in none);
        Console.WriteLine(new StringBuilder("chain").Append(1).Append('+').ToString() + Create(3).ToString());

        var report = new Report();
        for (int i = 0; i < 3; i++) { report.Add("n" + i, i * i); }
        report.Text.Append("end");
        Console.WriteLine(report.Finish() + report.Text.Length);
        if (report.Notes == null) { report.Notes = Create(2); }
        report.Notes!.Append("note");
        Console.WriteLine(report.Notes!.ToString());

        var many = new System.Collections.Generic.List<StringBuilder>();
        for (int i = 0; i < 4; i++) { many.Add(Create(i)); many[i].Append(i); }
        foreach (var each in many) { Console.Write(each.ToString() + ";"); }
        StringBuilder moved = many[3].Length > 3 ? Create(1) : new StringBuilder("no");
        string text = moved.ToString();
        moved.Append("later");
        Console.WriteLine(text + moved.ToString());
        return moved.Length;
    }
}
