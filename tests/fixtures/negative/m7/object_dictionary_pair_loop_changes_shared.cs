using System.Collections.Generic;

sealed class Item
{
    public int Value;
    public Item(int value) { Value = value; }
}

sealed class Stock
{
    public Dictionary<int, Item> Items = new Dictionary<int, Item>();

    public void Raise()
    {
        foreach (var (key, value) in Items) { value.Value += key; }
    }
}

static class Program
{
    static void Change(in Stock stock) { stock.Raise(); }

    static int Main()
    {
        var stock = new Stock();
        Change(in stock);
        return 0;
    }
}
