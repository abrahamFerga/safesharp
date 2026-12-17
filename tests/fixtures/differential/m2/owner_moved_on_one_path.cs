sealed class Box { public int Value; }

static class Program
{
    static int Take(Box box) { return box.Value; }
    static Box Pass(Box box) { return box; }
    static Box Make(int value) { var box = new Box(); box.Value = value; return box; }

    static int Main()
    {
        int total = 0;
        int i = 0;
        while (i < 4)
        {
            var a = Make(i);
            if (i == 1 || i == 3) total = total + Take(a);
            i = i + 1;
        }
        return total + 2;
    }
}
