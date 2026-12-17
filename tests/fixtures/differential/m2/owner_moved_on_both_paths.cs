sealed class Box { public int Value; }

static class Program
{
    static int Take(Box box) { return box.Value; }
    static Box Pass(Box box) { return box; }
    static Box Make(int value) { var box = new Box(); box.Value = value; return box; }

    static int Main()
    {
        var a = Make(4);
        int r;
        if (a.Value > 3) { r = Take(a); } else { var b = a; r = b.Value - 1; }
        a = Make(5);
        return r + a.Value;
    }
}
