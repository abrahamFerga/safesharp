using System;

sealed class Item { public string Name { get; } public int Id; public Item(string name, int id) { Name = $"{name}#{id}"; Id = id; } }

static class Program
{
    static string Describe(in Item item) => $"{item.Name} ({item.Id}, {item.Id > 1})";

    static int Main()
    {
        var item = new Item("n" + 1, 2);
        string s = $"{item.Name}";
        Console.WriteLine(s);
        Console.WriteLine(Describe(in item));
        string nested = $"a{$"b{item.Id}c{'d'}"}e{{}}{true}";
        Console.WriteLine(nested);
        string empty = $"{""}{s.Substring(s.Length)}";
        Console.WriteLine(empty.Length);
        Console.WriteLine($"{(byte)200}{(short)-5}{-6L}{7UL}" + $"{8u}" + '9');
        string parts = $"{s}" + $"{nested}" + 1;
        Console.Write(parts);
        Console.WriteLine();
        Console.WriteLine($"");
        return parts.Length;
    }
}
