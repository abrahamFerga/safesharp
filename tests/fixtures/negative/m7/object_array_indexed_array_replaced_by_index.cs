sealed class Item
{
    public int[] Kids = new int[] { 10, 20, 30 };
}

static class Program
{
    static int Shrink(ref int[] kids) { kids = new int[] { 7, 8 }; return 1; }

    static int Main()
    {
        var a = new Item?[] { new Item() };
        return a[0]!.Kids[Shrink(ref a[0]!.Kids)];
    }
}
