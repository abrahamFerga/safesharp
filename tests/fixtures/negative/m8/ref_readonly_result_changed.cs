sealed class Item
{
    public int Value;
    public Item(int value) { Value = value; }
}

static class Program
{
    static ref readonly Item View(ref Item b) => ref b;

    static int Main()
    {
        var b = new Item(1);
        View(ref b).Value++;
        return b.Value;
    }
}
