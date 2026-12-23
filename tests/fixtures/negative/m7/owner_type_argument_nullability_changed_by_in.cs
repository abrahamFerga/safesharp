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
    static int Read(in Cell<Item> cell) => cell.Value.Value;

    static int Main()
    {
        Cell<Item?> maybe = new Cell<Item?>(null);
        Read(in maybe);
        return 0;
    }
}
