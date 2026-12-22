sealed class Item
{
    public int Value;
    public Item(int value) { Value = value; }
}

static class Program
{
    static int Main()
    {
        var a = new Item?[3];
        for (int i = 0; i < a.Length; i++)
        {
            a[i] = new Item(i);
        }

        for (int i = 0; i < a.Length; i++)
        {
            a[i]!.Value += 10;
        }

        var middle = a[1];
        middle!.Value *= 2;
        foreach (var item in a)
        {
            item!.Value++;
        }

        return a[0]!.Value + a[1]!.Value + a[2]!.Value;
    }
}
