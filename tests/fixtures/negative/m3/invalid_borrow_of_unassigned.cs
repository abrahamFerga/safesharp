sealed class Box { public int Value; public int Other; public bool Flag; }

static class Program
{
    static int Read(in int value) { return value; }
    static void Add(ref int target, int amount) { target = target + amount; }
    static int Main()
    {
        int x;
        ref int r = ref x;
        return 0;
    }
}
