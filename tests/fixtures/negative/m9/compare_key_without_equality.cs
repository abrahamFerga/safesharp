using System;
using System.Collections.Generic;

sealed class Item
{
    public int Value;
}

static class Program
{
    static int Main()
    {
        var keys = new HashSet<Item>();
        return keys.Count;
    }
}
