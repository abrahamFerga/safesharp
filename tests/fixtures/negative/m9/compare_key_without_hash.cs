using System;
using System.Collections.Generic;

sealed class Item : IEquatable<Item>
{
    public int Value;

    public bool Equals(Item? other) => other != null && other.Value == Value;
}

static class Program
{
    static int Main()
    {
        var keys = new HashSet<Item>();
        return keys.Count;
    }
}
