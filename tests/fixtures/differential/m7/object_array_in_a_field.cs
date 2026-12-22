sealed class Item
{
    public int Value;
    public Item(int value) { Value = value; }
}

sealed class Shelf
{
    private Item?[] _items = new Item?[3];
    public Item? this[int i] => _items[i];
    public void Put(int i, Item item) { _items[i] = item; }
}

static class Program
{
    static int Main()
    {
        var s = new Shelf();
        s.Put(0, new Item(3));
        s.Put(2, new Item(4));
        s[2]!.Value += 10;
        var a = s[0];
        var b = s[2];
        return a!.Value * 10 + b!.Value;
    }
}
