sealed class Box { public int Value; }

static class Program
{
    static int Take(Box box) { return box.Value; }
    static Box Pass(Box box) { return box; }
    static Box Make(int value) { var box = new Box(); box.Value = value; return box; }

    static int Main()
    {
        var a = Make(1);
        int total = 0;
        int i = 1;
        while (i < 6)
        {
            total = total + Take(a);
            i = i + 1;
            a = Make(i);
        }
        return total;
    }
}
