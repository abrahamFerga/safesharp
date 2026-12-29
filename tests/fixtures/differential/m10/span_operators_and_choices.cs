using System;

struct Total
{
    public int Value;

    public static Total operator +(Total total, ReadOnlySpan<int> items)
    {
        foreach (int item in items)
        {
            total.Value += item;
        }

        return total;
    }

    public static Total operator *(ReadOnlySpan<int> items, Total total)
    {
        total.Value *= items[0];
        return total;
    }
}

struct Table
{
    public int[]? Items;
    public string? Name;

    // The struct can be the owner if the caller lends it.
    public static ReadOnlySpan<char> Start(in Table table, int length)
    {
        if (table.Name == null)
        {
            return default;
        }

        return table.Name.AsSpan(0, Math.Min(length, table.Name.Length));
    }

    public static Span<int> All(ref Table table)
    {
        if (table.Items == null)
        {
            return default;
        }

        return table.Items;
    }
}

static class Program
{
    private static void Print(ReadOnlySpan<int> span)
    {
        Console.Write($"[{span.Length}]");
        foreach (int x in span)
        {
            Console.Write($" {x}");
        }

        Console.WriteLine();
    }

    private static bool Is(int n)
    {
        Console.Write($"{n}? ");
        return n % 2 == 1;
    }

    static int Main()
    {
        Total total = new Total { Value = 1 };
        ReadOnlySpan<int> items = [1, 2];
        total = total + items;
        total += items.Slice(1);
        total = total + new int[] { total.Value, 6 };
        total = items.Slice(1) * total;
        Console.WriteLine(total.Value);

        Table table = new Table { Items = new int[] { 7, 8 }, Name = "table" };
        Table.All(ref table)[0] = 9;
        Print(Table.All(ref table));
        Console.WriteLine(Table.Start(in table, 3).ToString() + Table.Start(in table, 9).ToString());
        Table empty = default;
        Print(Table.All(ref empty));

        // Null, also as 'default' of an array, is an empty span.
        int[] a = { 5, 6 };
        Span<int> span = Is(1) ? new int[] { 3 } : default;
        Print(span);
        span = Is(2) ? new int[] { total.Value } : default;
        Print(span);
        span = Is(3) ? null : a;
        Print(span);
        span = Is(4) ? null : a;
        span[0]++;
        Print(a);
        Print((Is(5) ? a : null).AsSpan(1));
        ReadOnlySpan<char> text = Is(6) ? "a" + total.Value : default;
        Console.WriteLine($"<{text.ToString()}>");
        return 0;
    }
}
