readonly struct Cat { public Cat(int age) { Age = age; } public int Age { get; } }
struct Dog { public int Weight; }
union Pet(Cat, Dog, int);

static class Program
{
    static void F(Pet p) { System.Console.WriteLine($"{p}"); }

    static int Main() { return 0; }
}
