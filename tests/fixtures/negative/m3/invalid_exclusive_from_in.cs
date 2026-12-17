sealed class Box { public int Value; public int Other; public bool Flag; }

static class Program
{
    static void F(in int p) { ref int r = ref p; }
    static int Read(in int value) { return value; }
    static void Add(ref int target, int amount) { target = target + amount; }
    static int Main()
    {
        int x = 1;
        F(in x);
        return x;
    }
}
