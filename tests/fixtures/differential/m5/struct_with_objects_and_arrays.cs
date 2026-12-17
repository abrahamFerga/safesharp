struct Pair { public int A; public int B; public bool Flag; }
sealed class Box { public int Value; }
static class Program
{
    static Pair Make(int a, int b) { var p = new Pair(); p.A = a; p.B = b; return p; }
    static Pair Swap(Pair p) { int t = p.A; p.A = p.B; p.B = t; return p; }
    static int Total(Pair p) { if (p.Flag) { return p.A + p.B + 100; } return p.A + p.B; }
    static int AddTo(ref int target, int amount) { target = target + amount; return target; }
    static int Sum(in int a, in int b) { return a * 10 + b; }
    static int Mix(ref int target, Pair p) { target = target + p.B; return target; }
    static int Take(Box box, Pair p) { return box.Value * 4 + p.A * 6 + p.A; }

    static int Main()
    {
        var box = new Box();
        box.Value = 5;
        var values = new int[4];
        Pair p = Make(box.Value, values.Length);
        values[p.B - 1] = p.A;
        box.Value = Total(p) + values[3];
        return Take(box, p) + values[p.A - 2];
    }
}
