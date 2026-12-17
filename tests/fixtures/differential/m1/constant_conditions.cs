static class Program
{
    static int A(bool b) { while (true) { if (b) return 1; b = true; } }
    static int B() { if (true) return 2; else return 99; }
    static int C() { if (1 > 2) { return 98; } return 2; }
    static int D() { return 0; int dead = 97; return dead; }
    static int E(bool b) { while (true || b) { if (b) return 10; b = true; } return 96; }
    static int F(bool b) { if (false && b) return 95; if (!(true || b)) return 94; return 20; }
    static int Main() { return A(false) + B() + C() + D() + E(false) + F(true); }
}
