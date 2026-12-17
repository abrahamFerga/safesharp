sealed class Box { public int Value; public int Other; public bool Flag; }

static class Program
{
    static Box Make() { return new Box(); }
    static int Read(in int value) { return value; }
    static void Add(ref int target, int amount) { target = target + amount; }
    static int Main()
    {
        ref int r = ref Make().Value;
        return r;
    }
}
