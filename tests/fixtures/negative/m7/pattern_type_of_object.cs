readonly struct Cat { public Cat(int age) { Age = age; } public int Age { get; } }
struct Dog { public int Weight; }
union Pet(Cat, Dog, int);

static class Program
{
    static bool F(int[]? a) => a is int[] b;

    static int Main() { return 0; }
}
