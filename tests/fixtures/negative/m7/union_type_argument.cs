readonly struct Cat { public Cat(int age) { Age = age; } public int Age { get; } }
struct Dog { public int Weight; }
union Pet(Cat, Dog, int);

static class Program
{
    static T Same<T>(T x) => x;
    static Pet F(Pet p) => Same(p);

    static int Main() { return 0; }
}
