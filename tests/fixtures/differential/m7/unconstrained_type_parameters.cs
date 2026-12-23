sealed class Cell<T> { public int Value; }

sealed class Unused<T>
{
    private T _value;
    public Unused(T value) { _value = value; }
    public T Get() => _value;
}

static class Program
{
    static int F<T>(int x) { return x; }
    static T NeverCalled<T>(T x) { return x; }

    static int Main()
    {
        return F<int>(42) + new Cell<int>().Value;
    }
}
