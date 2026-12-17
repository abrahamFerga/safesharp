sealed class Box { public int Value; public int Other; public bool Flag; }

static class Program
{
    static ref int F() { int x = 1; return ref x; }
    static int Read(in int value) { return value; }
    static void Add(ref int target, int amount) { target = target + amount; }
    static int Main()
    {
        return F();
    }
}
