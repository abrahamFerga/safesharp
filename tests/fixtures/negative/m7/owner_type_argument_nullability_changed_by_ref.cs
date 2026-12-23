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
    static void Clear(ref Cell<Item?> cell) { cell.Value = null; }

    static int Main()
    {
        Cell<Item> full = new Cell<Item>(new Item(1));
        Clear(ref full);
        return 0;
    }
}
