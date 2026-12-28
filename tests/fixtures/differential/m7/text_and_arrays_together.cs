using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text;

enum Kind : byte { B = 2, A = 1, C = 200 }

struct Pair
{
    public string? Name;
    public int Value;
}

sealed class Person
{
    public string Name { get; set; } = "  Ada Lovelace ";
    public string? Nick;
    public string[] Tags = { "z", "b", "a" };
    public int[] Numbers = { 3, 1, 2 };
    public string First() => Name.Trim().Split(' ')[0];
    public void SortTags() { Array.Sort(Tags); Array.Sort(this.Numbers); }
}

static class Program
{
    static string Twice(string s) { Console.WriteLine($"<{s}>"); return s + s; }

    static string[] Early(string s, bool stop)
    {
        string[] parts = s.Split(',');
        if (stop) { return s.Split(';'); }
        Array.Reverse(parts);
        return parts;
    }

    static int Sum(string text)
    {
        int sum = 0;
        foreach (string p in text.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            if (!int.TryParse(p, out int n)) { continue; }
            sum += n;
            if (sum > 100) { break; }
        }
        return sum;
    }

    static bool TryBoth(string a, string b, out int x, out long y)
    {
        y = 0;
        return int.TryParse(a, out x) && long.TryParse(b, out y);
    }

    static T Last<T>(List<T> items) where T : unmanaged => items[items.Count - 1];

    static void Main()
    {
        var p = new Person();
        Console.WriteLine(p.First().ToUpperInvariant().PadLeft(6, '.') + p.Name.TrimEnd().Length);
        p.SortTags();
        Console.WriteLine(string.Join(p.Name.Trim(), p.Tags) + "|" + string.Join('-', p.Tags) + p.Numbers[0] + p.Numbers[2]);
        p.Nick = p.Nick ?? "x";
        if (p.Nick != null) { Console.WriteLine(p.Nick!.Insert(1, Twice("k")).Replace("k", "")); }
        Console.WriteLine(Twice("a").Contains(Twice("a")).CompareTo(false));
        Console.WriteLine(string.Join(",", Early("a,b;c", true)) + string.Join(",", Early("a,b;c", false)));
        Console.WriteLine(Sum(" 1, x,, 20,99999999999, +3,-4 ,90,1000"));
        Console.WriteLine($"{TryBoth("5", "6", out int a, out long b)} {a} {b}  {TryBoth("5", "z", out a, out b)} {a} {b}");
        Kind[] kinds = { Kind.C, Kind.B, Kind.A };
        Array.Sort(kinds);
        Console.WriteLine((int)kinds[0] + " " + (int)kinds[1] + " " + (int)kinds[2] + " " + Array.IndexOf(kinds, Kind.C));
        var pairs = new Pair[3];
        pairs[1].Name = "q"; pairs[1].Value = 7;
        Array.Fill(pairs, pairs[1]);
        Array.Reverse(pairs);
        var copy = new Pair[2];
        Array.Copy(pairs, 1, copy, 0, 2);
        pairs[2].Name = "r";
        Console.WriteLine(copy[1].Name + copy[0].Value + pairs[2].Name + Array.IndexOf(copy, pairs[0]) + Array.IndexOf(copy, pairs[2]));
        string?[] maybe = new string?[4];
        maybe[2] = "m" + a;
        Array.Sort(maybe);
        Console.WriteLine(string.Join("/", maybe) + Array.IndexOf(maybe, null) + Array.LastIndexOf(maybe, null) + Array.IndexOf(maybe, "m5"));
        Array.Clear(maybe);
        Console.WriteLine(maybe[3] == null);
        var list = new List<string>();
        for (int i = 0; i < 20; i++) { list.Add(((i * 7) % 20).ToString("D2") + (char)('a' + i % 3)); }
        list.Sort();
        Console.WriteLine(string.Concat(list) + string.Join(" ", list));
        string[] array = list.ToArray();
        list.Clear();
        Array.Copy(array, 0, array, 1, array.Length - 1);
        Array.Copy(array, 5, array, 2, 10);
        Console.WriteLine(string.Join(' ', array));
        for (int i = 0; i < 3; i++) { array = string.Join(",", array).Split(',', 5 - i); Console.WriteLine(array.Length + array[array.Length - 1]); }
        string s = "x";
        s = s.PadRight(3, 'y').Replace('y', s[0]);
        s += s.IndexOf("xx", 1, StringComparison.Ordinal);
        Console.WriteLine(s);
        var sb = new StringBuilder();
        sb.Append($"{s,8}|{s,-8}|{a:X4}{(byte)a,5:D3}{true,6}{'c',-3}|");
        Console.WriteLine(sb.ToString());
        char[] chars = "hello".ToCharArray();
        Array.Sort(chars);
        Console.WriteLine(new string(chars) + "".ToCharArray().Length + char.ToUpperInvariant(chars[0]));
        var nums = new List<int> { 4, 5 };
        Console.WriteLine(Last(nums).CompareTo(4) + 3.5.CompareTo(double.NaN) + (-0.0).CompareTo(0.0) + (double.NaN.Equals(double.NaN) ? 10 : 20));
        Console.WriteLine(BitOperations.PopCount(0xFFu) + BitOperations.Log2(0ul) + BitOperations.RotateLeft(1u, -1));
        Console.WriteLine("ß".ToUpperInvariant() + "ıİ".ToLowerInvariant().Length + "straße".EndsWith("SSE", StringComparison.OrdinalIgnoreCase));
        string? line = " \u00a0\u2003";
        Console.WriteLine(string.IsNullOrWhiteSpace(line) ? "blank" : line.Trim());
        while (!string.IsNullOrWhiteSpace(line = line == null ? null : line.Length > 2 ? "ab" : null)) { Console.WriteLine(line); }
    }
}
