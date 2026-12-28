using System.Collections.Generic;

static class Program
{
    static int Main()
    {
        var items = new SortedSet<int> { 1, 2 };
        foreach (int item in items)
        {
            items.Remove(item);
        }

        return items.Count;
    }
}
