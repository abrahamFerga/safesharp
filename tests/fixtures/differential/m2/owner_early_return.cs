sealed class Box { public int Value; }

static class Program
{
    static int Take(Box box) { return box.Value; }
    static Box Pass(Box box) { return box; }
    static Box Make(int value) { var box = new Box(); box.Value = value; return box; }

    static int Main()
    {
        var a = Make(1);
        var b = Make(2);
        if (a.Value > 5) return Take(a);
        {
            var c = Make(3);
            if (c.Value == 3) return Take(c);
            b.Value = c.Value;
        }
        return b.Value;
    }
}
