sealed class Item
{
    public int Value;
    public Item(int value) { Value = value; }
}

sealed class Box<T>
{
    private T? _value;
    public Box(T value) { _value = value; }
    public T? Look() => _value;
    public void Set(T value) { _value = value; }
    public void Clear() { _value = default; }
}

static class Program
{
    static int Main()
    {
        var box = new Box<Item>(new Item(1));
        var item = box.Look();
        box.Clear();
        return item == null ? 0 : 1;
    }
}
