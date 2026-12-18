sealed class Item
{
    public int Value;
    public Item(int value) { Value = value; }
}

static class Program
{
    static int Use(Item? item) => item == null ? 0 : item.Value;

    static int Main()
    {
        var a = new Item?[] { new Item(1) };
        return Use(a[0]);
    }
}
