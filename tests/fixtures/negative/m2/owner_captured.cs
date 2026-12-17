sealed class Box { public int Value; }
static class Program
{
    static int Main()
    {
        var a = new Box();
        int F() { return a.Value; }
        return F();
    }
}
