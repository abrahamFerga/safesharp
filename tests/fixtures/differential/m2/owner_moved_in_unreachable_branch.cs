sealed class Box { public int Value; }
static class Program
{
    static int Take(Box box) { return box.Value; }
    static int Main()
    {
        var a = new Box();
        a.Value = 5;
        if (false) { Take(a); }
        if (false) { a = a; }
        if (false) { a = new Box(); }
        while (false) { Take(a); }
        if (a.Value == 0 && false) { Take(a); }
        return a.Value;
        a = a;
        Take(a);
        Take(a);
    }
}
