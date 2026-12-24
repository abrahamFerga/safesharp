readonly struct Cat { public Cat(int age) { Age = age; } public int Age { get; } }
struct Dog { public int Weight; }
union Pet(Cat, Dog, int);

static class Program
{
    static void F() { var a = new Pet[2]; }

    static int Main() { return 0; }
}
