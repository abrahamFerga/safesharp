sealed class Item
{
    public int Value;
    public Item(int value) { Value = value; }
}

static class Program
{
    static int Main()
    {
        var a = new Item?[4];
        a[0] = new Item(1);
        a[2] = new Item(5);
        a[3] = new Item(7);
        int sum = 0;
        for (int i = 0; i < a.Length; i++)
        {
            var item = a[i];
            if (item != null)
            {
                sum += item.Value;
            }
        }
        return sum;
    }
}
