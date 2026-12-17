sealed class Box { public int Value; }

static class Program
{
    static int Take(Box box) { return box.Value; }
    static Box Pass(Box box) { return box; }
    static Box Make(int value) { var box = new Box(); box.Value = value; return box; }

    static int Main()
    {
        var a = Make(1);
        int first = Take(a);
        a = new Box();
        a.Value = a.Value + 32;
        return first + Take(a);
    }
}
