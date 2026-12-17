sealed class Box { public int Value; public int Other; public bool Flag; }

static class Program
{
    static int F(in int p) { return Read(in p); }
    static int Read(in int value) { return value; }
    static void Add(ref int target, int amount) { target = target + amount; }
    static int Main()
    {
        int x = 1;
        return F(in x);
    }
}
