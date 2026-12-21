sealed class Item
{
    public int Value;
    private int _reads;
    public Item(int value) { Value = value; }
    public int Prop { get { _reads++; return Value; } set { Value = value; } }
}

static class Program
{
    static int Renew(ref Item? slot) { slot = new Item(7); return 9; }

    static int Main()
    {
        var a = new Item?[] { new Item(3) };
        a[0]!.Prop += Renew(ref a[0]);
        return a[0]!.Value;
    }
}
