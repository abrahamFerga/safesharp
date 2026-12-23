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
    static int Read(Cell<Item> cell) => cell.Value.Value;

    static int Main()
    {
        Read(new Cell<Item?>(null));
        return 0;
    }
}
