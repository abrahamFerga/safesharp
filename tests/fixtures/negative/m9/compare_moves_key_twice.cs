using System;
using System.Collections.Generic;

sealed class Item : IEquatable<Item>
{
    public int Value;

    public bool Equals(Item? other) => other != null && other.Value == Value;

    public override int GetHashCode() => Value;
}

static class Program
{
    static int Main()
    {
        var items = new Dictionary<Item, int>();
        var item = new Item();
        items[item] = 1;
        items[item] = 2;
        return items.Count;
    }
}
