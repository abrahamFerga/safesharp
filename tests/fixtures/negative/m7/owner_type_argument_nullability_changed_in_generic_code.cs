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
    static void Clear<T>(Cell<T?> cell) { cell.Value = default; }
    static void Use<T>(Cell<T> cell)
    {
        Clear<T>(cell);
    }

    static int Main()
    {
        Use(new Cell<int>(1));
        return 0;
    }
}
