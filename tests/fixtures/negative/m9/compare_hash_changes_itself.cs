using System;
using System.Collections.Generic;

sealed class Item : IEquatable<Item>
{
    private int _count;

    public bool Equals(Item? other) => other != null && other._count == _count;

    public override int GetHashCode()
    {
        _count++;
        return _count;
    }
}

static class Program
{
    static int Main()
    {
        var keys = new HashSet<Item>();
        return keys.Count;
    }
}
