sealed class Item
{
    public int Value;
    public Item(int value) { Value = value; }
}

static class Program
{
    static int Main()
    {
        var a = new Item?[] { new Item(1), null };
        a[1] = a[0];
        return a[1]!.Value;
    }
}
