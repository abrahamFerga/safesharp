using System;

static class Program
{
    static void Print(in string?[] names)
    {
        foreach (var name in names)
        {
            Console.Write($"{name ?? "null"} ");
        }

        Console.WriteLine();
    }

    static void Main()
    {
        var names = new[] { "b", "a", "B", "ab", "", "\u00e9", "Z" };
        Array.Sort(names, StringComparer.Ordinal);
        foreach (string name in names)
        {
            Console.Write($"[{name.Length}{(name.Length > 0 ? (int)name[0] : 0)}] ");
        }

        Console.WriteLine();
        var some = new string?[] { "x", null, "c", null, "a" };
        Array.Sort(some, StringComparer.Ordinal);
        Print(in some);
        Array.Sort(array: some, comparer: StringComparer.Ordinal);
        Print(in some);

        // The input of sort_null_in_a_heap. With a comparer, .NET does not call a method of a string that is null.
        int[] keys = { 41, 50, -1, 13, -1, -1, 12, -1, -1, 18, 20, 50, 25, 27, 29, 31, 33, 35, 37, 39, 40, 50, 23, 15, 22, -1, 24, 16, 26, 17, 28, 50, 30, -1, 32, 19, 34, 14, 36, 21, 38 };
        var many = new string?[keys.Length];
        for (int i = 0; i < keys.Length; i++)
        {
            many[i] = i % 10 == 1 ? null : $"{keys[i] + 200}";
        }

        Array.Sort(many, StringComparer.Ordinal);
        Print(in many);
        var none = new string[0];
        Array.Sort(none, StringComparer.Ordinal);
        Console.WriteLine(none.Length);
    }
}
