sealed class Item
{
    public int Value;
    public Item(int value) { Value = value; }
}

static class Program
{
    static ref readonly Item?[] View(ref Item?[] a) => ref a;

    static int Main()
    {
        var a = new Item?[] { new Item(1), new Item(2) };
        foreach (var w in View(ref a))
        {
            w!.Value++;
        }

        return a[0]!.Value;
    }
}
