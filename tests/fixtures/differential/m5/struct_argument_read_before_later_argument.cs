struct Pair { public int A; public int B; public bool Flag; }
static class Program
{
    static Pair Make(int a, int b) { var p = new Pair(); p.A = a; p.B = b; return p; }
    static Pair Swap(Pair p) { int t = p.A; p.A = p.B; p.B = t; return p; }
    static int Total(Pair p) { if (p.Flag) { return p.A + p.B + 100; } return p.A + p.B; }
    static int AddTo(ref int target, int amount) { target = target + amount; return target; }
    static int Sum(in int a, in int b) { return a * 10 + b; }
    static int Mix(ref int target, Pair p) { target = target + p.B; return target; }
    static int Second(Pair p, int n) { return p.A + p.B + n - n + 5; }

    static int Main()
    {
        Pair p = Make(5, 10);
        int before = Second(p, AddTo(ref p.A, 4));
        return before + Total(p) - 5 - 5;
    }
}
