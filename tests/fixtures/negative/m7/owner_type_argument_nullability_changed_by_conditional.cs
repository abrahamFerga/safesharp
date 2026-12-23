sealed class Item
{
    public int Value;
    public Item(int value) { Value = value; }
}

sealed class Cell<T>
{
    public T Value;
    public Cell(T value) { Value = value; }
}

static class Program
{
    static Cell<Item> Make(bool first)
    {
        return first ? new Cell<Item>(new Item(1)) : new Cell<Item?>(null);
    }

    static int Main()
    {
        Make(true);
        return 0;
    }
}
