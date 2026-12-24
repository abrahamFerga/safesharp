readonly struct Cat { public Cat(int age) { Age = age; } public int Age { get; } }
struct Dog { public int Weight; }
union Pet(Cat, Dog, int);

static class Program
{
    static int F(string? s) => s is "a" ? s.Length : 0;

    static int Main() { return 0; }
}
