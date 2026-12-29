using System;
using System.Collections.Generic;

sealed class Item : IComparable<Item>
{
    public int CompareTo(Item? other)
    {
        var kept = new List<Item?>();
        kept.Add(other);
        return kept.Count;
    }
}

static class Program
{
    static int Main() => 0;
}
