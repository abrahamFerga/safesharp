sealed class Box { public int Value; }

static class Program
{
    static void Bump(ref int value) { value++; }
    static void Change(in Box box) { Bump(ref box.Value); }

    static int Main()
    {
        var a = new Box();
        Change(in a);
        return a.Value;
    }
}
