readonly struct Cat { public Cat(int age) { Age = age; } public int Age { get; } }
struct Dog { public int Weight; }
union Pet(Cat, Dog, int);
struct S { public Pet P; }
static class Program
{
    static int Main() { return 0; }
}
