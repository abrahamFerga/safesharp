sealed class Box<T>
{
    public T Value;
    public Box(T value) { Value = value; }
}

static class Program
{


    static int Main()
    {
        var box = new Box<string>("a");
        return 0;
    }
}
