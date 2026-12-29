using System;

struct Item
{
    public int Age;
}

static class Program
{
    static int Main()
    {
        Item[] items = { new Item(), new Item() };
        items.AsSpan().Sort();
        return items[0].Age;
    }
}
