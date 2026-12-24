readonly struct Cat { public Cat(int age) { Age = age; } public int Age { get; } }
struct Dog { public int Weight; }
union Pet(Cat, Dog, int);

static class Program
{
    static bool F(Pet p) => p is Cat c and Cat d;

    static int Main() { return 0; }
}
