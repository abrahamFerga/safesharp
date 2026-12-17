sealed class Box { public int Value; }

static class Program
{
    static void Change(in Box box) { box.Value = 1; }

    static int Main()
    {
        var a = new Box();
        Change(in a);
        return a.Value;
    }
}
