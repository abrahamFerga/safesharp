sealed class Item
{
    public int Value;
    public Item(int value) { Value = value; }
}

static class Program
{
    static int Main()
    {
        Item?[] a = { new Item(2), null, new Item(3) };
        var b = new Item?[] { new Item(10) };
        int n = 0;
        foreach (var item in a)
        {
            if (item != null)
            {
                n = n * 10 + item.Value;
            }
        }
        return n + b[0]!.Value + b.Length;
    }
}
