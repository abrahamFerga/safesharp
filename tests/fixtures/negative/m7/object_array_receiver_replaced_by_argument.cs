sealed class Item
{
    public int Value;
    public Item(int value) { Value = value; }
    public void Add(int x) { Value += x; }
}

static class Program
{
    static int Renew(ref Item? slot) { slot = new Item(5); return 9; }

    static int Main()
    {
        var a = new Item?[] { new Item(1) };
        a[0]!.Add(Renew(ref a[0]));
        return a[0]!.Value;
    }
}
