sealed class Box { public int Value; }
static class Program
{
    static int Main()
    {
        var a = new Box();
        var b = new Box();
        if (a == b) return 1;
        return 0;
    }
}
