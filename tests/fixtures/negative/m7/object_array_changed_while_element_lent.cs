sealed class Item
{
    public int Value;
    public Item(int value) { Value = value; }
}

static class Program
{
    static int Main()
    {
        var a = new Item?[] { new Item(1), new Item(2) };
        var x = a[0];
        a[1] = new Item(3);
        return x!.Value;
    }
}
