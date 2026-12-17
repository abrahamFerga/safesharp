sealed class Box { public int Value; public int Other; public bool Flag; }

static class Program
{
    static void F(ref int p) { Add(ref p, 1); }
    static int Read(in int value) { return value; }
    static void Add(ref int target, int amount) { target = target + amount; }
    static int Main()
    {
        int x = 1;
        F(ref x);
        return x;
    }
}
