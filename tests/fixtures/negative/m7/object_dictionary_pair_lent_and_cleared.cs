using System.Collections.Generic;

sealed class Item
{
    public int Value;
    public Item(int value) { Value = value; }
}

sealed class Stock
{
    public Item Label = new Item(200);
    public Dictionary<int, Item> Items = new Dictionary<int, Item>();

    public Item From(int first)
    {
        foreach (var (key, value) in Items)
        {
            if (key >= first) { return value; }
        }
        return Label;
    }
}

static class Program
{
    static int Main()
    {
        var stock = new Stock();
        stock.Items[2] = new Item(3);
        var found = stock.From(1);
        stock.Items.Clear();
        return found.Value;
    }
}
