readonly struct Cat { public Cat(int age) { Age = age; } public int Age { get; } }
struct Dog { public int Weight; }
union Pet(Cat, Dog, int);

static class Program
{
    static bool F(Pet p, Pet q) => p.Equals(q);

    static int Main() { return 0; }
}
