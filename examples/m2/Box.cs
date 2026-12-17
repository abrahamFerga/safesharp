sealed class Box { public int Value; }
static class Program
{
    static int Main()
    {
        var a = new Box();
        a.Value = 41;
        var b = a;
        b.Value = b.Value + 1;
        return b.Value;
    }
}
