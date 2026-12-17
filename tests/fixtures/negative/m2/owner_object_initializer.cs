sealed class Box { public int Value; }
static class Program
{
    static int Main()
    {
        var a = new Box() { Value = 1 };
        return a.Value;
    }
}
