using System.Collections.Generic;
using SafeSharp;

sealed class Item
{
    public int Number;
}

static class Program
{
    static int Main()
    {
        var items = new HashSet<(Shared<Item>?, int)>();
        return items.Count;
    }
}
