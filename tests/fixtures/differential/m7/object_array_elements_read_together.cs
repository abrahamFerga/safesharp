sealed class Item
{
    public int Value;
    public Item(int value) { Value = value; }
}

static class Program
{
    static int Main()
    {
        var a = new Item?[] { new Item(4), new Item(5) };
        var x = a[0];
        var y = a[1];
        return x!.Value * 10 + y!.Value;
    }
}
