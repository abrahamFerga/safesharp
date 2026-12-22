sealed class Item
{
    public int Value;
    public Item? Next;
    public Item(int value) { Value = value; }
}

static class Program
{
    static Item? Take(ref Item? slot) { var taken = slot; slot = null; return taken; }

    static int Main()
    {
        var a = new Item?[] { new Item(1), new Item(2) };
        a[0]!.Next = Take(ref a[1]);
        return a[0]!.Next!.Value;
    }
}
