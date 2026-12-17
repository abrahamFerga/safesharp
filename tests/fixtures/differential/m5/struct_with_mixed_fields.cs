struct Pair { public int A; public int B; public bool Flag; }
struct Mixed { public bool A; public bool B; public int N; public bool C; internal bool D; }
static class Program
{
    static Pair Make(int a, int b) { var p = new Pair(); p.A = a; p.B = b; return p; }
    static Pair Swap(Pair p) { int t = p.A; p.A = p.B; p.B = t; return p; }
    static int Total(Pair p) { if (p.Flag) { return p.A + p.B + 100; } return p.A + p.B; }
    static int AddTo(ref int target, int amount) { target = target + amount; return target; }
    static int Sum(in int a, in int b) { return a * 10 + b; }
    static int Mix(ref int target, Pair p) { target = target + p.B; return target; }
    static Mixed Invert(Mixed m) { m.A = !m.A; m.B = !m.B; m.C = !m.C; m.D = !m.D; return m; }

    static int Main()
    {
        var m = new Mixed();
        m.A = true;
        m.C = true;
        m.N = 7;
        Mixed n = Invert(m);
        if (!m.A || m.B || !m.C || m.D) { return 1; }
        if (n.A || !n.B || n.C || !n.D) { return 2; }
        return m.N * 10 + n.N;
    }
}
