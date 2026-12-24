readonly struct Cat { public Cat(int age) { Age = age; } public int Age { get; } }
struct Dog { public int Weight; }
union Pet(Cat, Dog, int);
union U(int, bool) { public U(int a, int b) : this(a + b) { } }
static class Program
{
    static int Main() { return 0; }
}
