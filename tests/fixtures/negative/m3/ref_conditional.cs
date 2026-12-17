sealed class Box { public int Value; public int Other; public bool Flag; }

static class Program
{
    static int Read(in int value) { return value; }
    static void Add(ref int target, int amount) { target = target + amount; }
    static int Main()
    {
        int x = 1;
        int y = 2;
        ref int r = ref (x > 0 ? ref x : ref y);
        return r;
    }
}
