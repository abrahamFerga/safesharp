sealed class Item
{
    public int Value;
    public Item(int value) { Value = value; }
}

static class Program
{
    static int Main()
    {
        var a = new Item?[2];
        a[0] = new Item(1);
        a[0] = new Item(2);
        a[1] = new Item(3);
        a[1] = null;
        a[1] = new Item(4);
        return a[0]!.Value * 10 + a[1]!.Value;
    }
}
