using System;
using System.Collections.Generic;

struct Label { public string? Text; public int Number; }

struct Inner { public Label In; }

sealed class Box<T>
{
    private T _value;
    public Box(T value) { _value = value; }
    public T Value => _value;
    public void Set(T value) { _value = value; }
}

static class Unused<T>
{
    public static int Two() => 2;
}

static class Program
{
    static T Same<T>(T x) => x;

    static void Fill(ref List<Label> list, Label value) { for (int i = 0; i < 3; i++) { list.Add(value); } }

    static void Take(KeyValuePair<string, string?> pair, out KeyValuePair<string, string?> copy) { copy = pair; }

    static int Main()
    {
        string made = "a" + 1;
        var box = new Box<string>(made);
        box.Set(box.Value + box.Value);
        var nullable = new Box<string?>(null);
        nullable.Set("b" + 2);
        nullable.Set(null);
        Console.WriteLine($"{box.Value} {nullable.Value ?? "null"} {Same(made)} {Same<string?>(null) ?? "none"}");

        var label = new Label { Text = "t" + 3, Number = 4 };
        var labels = new List<Label>();
        Fill(ref labels, Same(label));
        labels[1] = new Label { Number = 9 };
        Label[] copies = labels.ToArray();
        foreach (var l in copies) { Console.Write((l.Text ?? "-") + l.Number + ";"); }
        Console.WriteLine($"{labels.IndexOf(new Label { Number = 9 })} {labels.Contains(new Label { Text = "t3", Number = 4 })} {labels.Contains(new Label { Text = "t3" })}");

        var pair = new KeyValuePair<int, Label>(Unused<string>.Two() + 3, label);
        var inner = new Dictionary<int, Inner>();
        inner[pair.Key] = new Inner { In = pair.Value };
        Console.WriteLine($"{inner[5].In.Text} {inner.ContainsKey(4)}");

        var set = new HashSet<Label>();
        Console.WriteLine($"{set.Add(label)} {set.Add(new Label { Text = "t" + 3, Number = 4 })} {set.Add(default)} {set.Contains(new Label())} {set.Count}");

        Take(new KeyValuePair<string, string?>("k" + 1, null), out var copy);
        var second = copy;
        copy = new KeyValuePair<string, string?>("k" + 2, second.Key);
        Console.WriteLine($"{second.Key}{second.Value ?? "null"} {copy.Key}{copy.Value}");

        var lists = new Dictionary<string, List<string>>();
        for (int i = 0; i < 10; i++)
        {
            string key = "l" + i % 3;
            if (!lists.ContainsKey(key)) { lists[key] = new List<string>(); }
            lists[key].Add("v" + i);
        }

        foreach (var (key, list) in lists) { Console.Write($"{key}:{list[0]}..{list[list.Count - 1]} "); }
        foreach (string key in lists.Keys) { Console.Write(key); }
        if (lists.Remove("l1", out var gone)) { Console.Write(gone.Count); }
        Console.WriteLine();

        var nullables = new List<string?> { null, "x", null };
        nullables.Insert(1, "y" + 1);
        string?[] all = nullables.ToArray();
        nullables.Clear();
        foreach (string? s in all) { Console.Write(s ?? "0"); }
        Console.WriteLine();
        return all.Length;
    }
}
