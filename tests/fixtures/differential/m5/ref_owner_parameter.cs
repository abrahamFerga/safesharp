sealed class Box { public int Value; public int Other; public bool Flag; }

static class Program
{
    static void F(ref Box p) { p.Value = 1; }
    static int Read(in int value) { return value; }
    static void Add(ref int target, int amount) { target = target + amount; }
    static int Main()
    {
        var b = new Box();
        F(ref b);
        return b.Value;
    }
}
