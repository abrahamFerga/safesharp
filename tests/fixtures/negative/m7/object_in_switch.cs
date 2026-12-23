sealed class Item { public int Value; }

static class Program
{
    static int Main()
    {
        var item = new Item { Value = 1 };
        switch (item)
        {
            default:
                return item.Value;
        }
    }
}
