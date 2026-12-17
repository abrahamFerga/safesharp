sealed class Box { public int Value; }
static class Program
{
    static int Main()
    {
        var a = new Box();
        Box b;
        var c = b = a;
        return c.Value;
    }
}
