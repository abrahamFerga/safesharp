sealed class Box { public int Value; }

static class Program
{
    static void Set(ref Box box, ref int value) { box = new Box(); value = 1; }

    static int Main()
    {
        var a = new Box();
        Set(ref a, ref a.Value);
        return a.Value;
    }
}
