sealed class Box { public int Value; }

static class Program
{
    static int Take(Box box) { return box.Value; }
    static Box Pass(Box box) { return box; }
    static Box Make(int value) { var box = new Box(); box.Value = value; return box; }

    static int Main()
    {
        var a = Make(5);
        var b = Make(1);
        bool skipped = b.Value == 2 && Take(b) == 1;
        if (skipped || a.Value != 5) return 1;
        return Take(a);
    }
}
