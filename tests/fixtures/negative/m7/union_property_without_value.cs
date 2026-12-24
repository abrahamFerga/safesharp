readonly struct Cat { public Cat(int age) { Age = age; } public int Age { get; } }
struct Dog { public int Weight; }
union Pet(Cat, Dog, int);
sealed class C { public Pet P { get; set; } }
static class Program
{
    static int Main() { return 0; }
}
