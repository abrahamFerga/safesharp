readonly struct Cat { public Cat(int age) { Age = age; } public int Age { get; } }
struct Dog { public int Weight; }
union Pet(Cat, Dog, int);

static class Program
{
    static int[] F(int i) => i switch { 1 => new int[1], _ => new int[2] };

    static int Main() { return 0; }
}
