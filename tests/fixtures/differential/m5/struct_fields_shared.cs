struct Pair { public int A; public int B; public bool Flag; }
static class Program
{
    static Pair Make(int a, int b) { var p = new Pair(); p.A = a; p.B = b; return p; }
    static Pair Swap(Pair p) { int t = p.A; p.A = p.B; p.B = t; return p; }
    static int Total(Pair p) { if (p.Flag) { return p.A + p.B + 100; } return p.A + p.B; }
    static int AddTo(ref int target, int amount) { target = target + amount; return target; }
    static int Sum(in int a, in int b) { return a * 10 + b; }
    static int Mix(ref int target, Pair p) { target = target + p.B; return target; }

    static int Main()
    {
        Pair p = Make(1, 2);
        int n = Sum(in p.A, in p.B);
        ref readonly int r = ref p.A;
        Pair q = p;
        return n + q.B + r;
    }
}
