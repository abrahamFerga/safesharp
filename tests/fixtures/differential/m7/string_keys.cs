using System;
using System.Collections.Generic;

enum Kind { A, B }
struct Key { public string? Name; public Kind Kind; }

static class Program
{
    static int Total(in Dictionary<string, int> counts, string name) => counts.TryGetValue(name, out int n) ? n : -1;

    static KeyValuePair<string, int> Best(in Dictionary<string, int> counts)
    {
        var best = new KeyValuePair<string, int>("none", 0);
        foreach (KeyValuePair<string, int> pair in counts) { if (pair.Value > best.Value) { best = pair; } }
        return best;
    }

    static int Main()
    {
        var counts = new Dictionary<string, int>();
        string text = "the cat and the dog and the bird, a cat";
        string word = "";
        for (int i = 0; i <= text.Length; i++)
        {
            if (i < text.Length && text[i] >= 'a') { word += text[i]; continue; }
            if (word.Length > 0) { counts[word] = counts.ContainsKey(word) ? counts[word] + 1 : 1; }
            word = "";
        }
        counts.Remove("a" + "nd"); counts.Add("new" + 1, 9); counts.TryAdd("cat", 100);
        foreach (var pair in counts) { Console.Write($"{pair.Key}={pair.Value};"); }
        foreach (var (key, value) in counts) { Console.Write(key + value); }
        var best = Best(in counts);
        Console.WriteLine($"{best.Key} {best.Value} {counts.Count}");
        if (counts.Remove("bird", out int gone)) { Console.WriteLine(gone); }
        var names = new Dictionary<string, string>();
        for (int i = 0; i < 300; i++) { names["k" + i % 90] = "v" + i; }
        for (int i = 0; i < 80; i += 3) { names.Remove("k" + i); }
        for (int i = 0; i < 10; i++) { names.Add("n" + i, "w"); }
        int sum = 0;
        foreach (var (k, v) in names) { sum = sum * 31 + k.Length * 7 + v[v.Length - 1] + k[k.Length - 1]; }
        Console.WriteLine(sum);
        if (names.TryGetValue("k85", out var got)) { Console.WriteLine(got); }
        Console.WriteLine(names["n3"] + names.Count);
        var set = new HashSet<string>();
        for (int i = 0; i < 100; i++) { set.Add("s" + i * i % 37); }
        foreach (string s in set) { Console.Write(s + " "); }
        Console.WriteLine($"{set.Contains("s" + 36)} {set.Contains("S36")} {set.Remove("s0")} {set.Count}");
        set.Clear(); set.Add(""); Console.WriteLine(set.Contains(string.Empty));
        var keys = new Dictionary<Key, List<string>>();
        keys[new Key { Name = "a" + 1, Kind = Kind.B }] = new List<string>();
        keys[new Key { Kind = Kind.B }] = new List<string>();
        keys[new Key { Name = "a1", Kind = Kind.B }].Add("x" + 1);
        Console.WriteLine($"{keys.Count} {keys.ContainsKey(new Key { Kind = Kind.A })} {keys[new Key { Name = "a1", Kind = Kind.B }][0]}");
        var maybe = new Dictionary<string, string?>();
        maybe["a"] = null; maybe["b"] = "c" + 1;
        foreach (var pair in maybe) { Console.Write(pair.Key + (pair.Value ?? "null")); }
        return Total(in counts, "the") * 10 + Total(in counts, "zebra");
    }
}
