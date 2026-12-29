using System;

struct Table
{
    private readonly int[]? _items;

    public Table(int[] items) { _items = items; }

    public ReadOnlySpan<int> Rest()
    {
        if (_items == null) { return default; }
        return _items.AsSpan(1);
    }
}

static class Program
{
    static int Main()
    {
        Table table = new Table(new int[] { 1, 2 });
        return table.Rest().Length;
    }
}
