sealed class Item
{
    public int Value;
    public Item(int value) { Value = value; }
}

static class Program
{
    static int Main()
    {
        var a = new Item?[] { new Item(7) };
        ref Item r = ref a[0]!;
        return r.Value;
    }
}
