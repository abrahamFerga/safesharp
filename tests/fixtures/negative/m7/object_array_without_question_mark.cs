sealed class Item
{
    public int Value;
    public Item(int value) { Value = value; }
}

static class Program
{
    static int Main()
    {
        var a = new Item[2];
        a[0] = new Item(1);
        return a[0].Value;
    }
}
