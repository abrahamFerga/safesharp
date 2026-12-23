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


    static int Main()
    {
        Cell<Item> full = new Cell<Item>(new Item(1));
        Cell<Item?> maybe = full;
        maybe.Value = null;
        return 0;
    }
}
