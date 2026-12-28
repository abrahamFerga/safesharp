interface IShape
{
    int Area();
}

sealed class Box
{
    public IShape? Shape;
}

static class Program
{
    static int Main() => 0;
}
