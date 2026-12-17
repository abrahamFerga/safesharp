sealed class Box { public int Value; }
static class Program
{
    static int F(object o) { return 0; }
    static int Main()
    {
        var a = new Box();
        return F(a);
    }
}
