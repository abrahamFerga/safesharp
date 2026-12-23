sealed class Box<T>
{
    private T _value;
    public Box(T value) { _value = value; }
    public T Value { get => _value; set => _value = value; }
}

static class Program
{


    static int Main()
    {
        new Box<int>(1).Value = 2;
        return 0;
    }
}
