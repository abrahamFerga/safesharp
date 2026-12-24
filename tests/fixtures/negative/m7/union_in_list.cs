readonly struct Cat { public Cat(int age) { Age = age; } public int Age { get; } }
struct Dog { public int Weight; }
union Pet(Cat, Dog, int);

static class Program
{
    static void F(in System.Collections.Generic.List<Pet> l) { }

    static int Main() { return 0; }
}
