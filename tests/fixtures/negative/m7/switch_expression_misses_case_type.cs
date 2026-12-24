readonly struct Cat { public Cat(int age) { Age = age; } public int Age { get; } }
struct Dog { public int Weight; }
union Pet(Cat, Dog, int);

static class Program
{
    static int F(Pet p) => p switch { Cat c => c.Age, int i => i };

    static int Main() { return 0; }
}
