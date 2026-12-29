using System;

sealed class Item { }

static class Program
{
    static int Main()
    {
        Item?[] items = { new Item() };
        ReadOnlySpan<Item?> span = items;
        return span.Length;
    }
}
