sealed class Item
{
    public int Value;
    public Item(int value) { Value = value; }
}

sealed class Holder
{
    public Item? Found;
    public void Clear() { Found = null; }
}

static class Program
{
    static void Drop<T>(T value) { }

    static int Main()
    {
        var holder = new Holder { Found = new Item(1) };
        if (holder.Found != null)
        {
            holder.Clear();
            Drop(holder.Found);
        }
        return 0;
    }
}
