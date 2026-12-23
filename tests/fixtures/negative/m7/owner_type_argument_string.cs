sealed class Box<T>
{
    private T _value;
    public Box(T value) { _value = value; }
    public T Value => _value;
    public void Set(T value) { _value = value; }
}

static class Program
{
    static int Main() { return new Box<string>("a").Value == "a" ? 1 : 0; }
}
