using System.Collections.Generic;

sealed class Item
{
    public int Value;
}

static class Program
{
    static int Main()
    {
        var items = new SortedDictionary<int, Item>();
        return items.TryGetValue(1, out var item) ? item.Value : 0;
    }
}
