static class Program
{
    static int F(i32 a) { return 1; }
    static int F(int a) { return 2; }
    static int F(Empty a) { return 3; }
    static int F(main a) { return 4; }
    static int Main()
    {
        if (F(new i32()) != 1 || F(0) != 2 || F(new Empty()) != 3 || F(new main()) != 4) return 1;
        Größe a = new Größe(); // 'var' is a class here.
        a.Δ = 3;
        var b = new var();
        b.X = a.Δ;
        return b.X - 3;
    }
}

public sealed class i32 { public int Value; }
internal sealed class main { public int Value; }
sealed class Empty { }
sealed class Größe { public int Δ; }
sealed class var { public int X; }
