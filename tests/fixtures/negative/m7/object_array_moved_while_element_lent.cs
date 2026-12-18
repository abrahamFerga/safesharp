sealed class Item
{
    public int Value;
    public Item(int value) { Value = value; }
}

static class Program
{
    static int Main()
    {
        var a = new Item?[] { new Item(1) };
        var x = a[0];
        var b = a;
        return x!.Value + b.Length;
    }
}
