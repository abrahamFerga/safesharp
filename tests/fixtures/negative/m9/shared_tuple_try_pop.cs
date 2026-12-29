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
        var items = new Stack<(Shared<Item>, int)>();
        if (items.TryPop(out var pair))
        {
            return pair.Item2;
        }

        return 0;
    }
}
