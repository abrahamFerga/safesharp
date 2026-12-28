using System;
using System.Collections.Generic;

struct Item
{
    public double Value;
}

static class Program
{
    static int Main()
    {
        var keys = new HashSet<Item>();
        return keys.Count;
    }
}
