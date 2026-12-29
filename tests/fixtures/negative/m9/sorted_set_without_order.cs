using System.Collections.Generic;

struct Item
{
    public int Value;
}

static class Program
{
    static int Main()
    {
        var items = new SortedSet<Item>();
        return items.Count;
    }
}
