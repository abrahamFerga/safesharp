using System;
using System.Collections.Generic;
using SafeSharp;

static class Program
{
    static void Main()
    {
        Shared<Config> a = new Shared<Config>(new Config("main", 3));
        var b = a;
        Console.WriteLine(a.Value.Name);
        Console.WriteLine(b.Value.Size);
        Console.WriteLine(a == b);
        Console.WriteLine(a != new Shared<Config>(new Config("main", 3)));
        var list = new List<Shared<Config>>();
        for (int i = 0; i < 5; i++) { list.Add(i % 2 == 0 ? a : b); }
        Console.WriteLine(list[3] == a);
        b = new Shared<Config>(new Config("other", 9));
        list[1] = b;
        foreach (var s in list) { Console.WriteLine($"{s.Value.Name} {s.Value.Size} {s == a}"); }
        var n = new Node { Config = b, Next = new Node { Config = null } };
        Console.WriteLine(n.Next!.Config == null);
        Console.WriteLine(n.Config == b);
        if (n.Config != null) { Console.WriteLine(n.Config.Value.Name); }
        var d = new Dictionary<string, Shared<Config>>();
        d["x"] = a; d["y"] = b;
        if (d.TryGetValue("x", out var found)) { Console.WriteLine(found.Value.Name); }
        if (d.Remove("y", out var gone)) { Console.WriteLine(gone.Value.Name); }
        var numbers = new Shared<int>(7);
        var names = new Shared<string>("seven");
        Console.WriteLine(numbers.Value + names.Value.Length);
        Shared<Config> later;
        if (list.Count > 3) { later = a; } else { later = b; }
        Console.WriteLine(later.Value.Name);
        Get(out var e);
        Console.WriteLine((e ?? a).Value.Name);
        Shared<Config>?[] array = new Shared<Config>?[3];
        array[1] = b;
        foreach (var x in array) { Console.WriteLine(x is null ? "-" : x.Value.Name); }
        var c = Find(list, 9).Value;
        Console.WriteLine(c.Name);
    }

    static void Get(out Shared<Config>? r) { r = null; }
    static Shared<Config> Find(List<Shared<Config>> list, int size)
    {
        for (int i = 0; i < list.Count; i++) { if (list[i].Value.Size == size) { return list[i]; } }
        return list[0];
    }
}

sealed class Config
{
    public string Name { get; }
    public int Size { get; }
    public Config(string name, int size) { Name = name; Size = size; }
}
sealed class Node { public Shared<Config>? Config; public Node? Next; }
