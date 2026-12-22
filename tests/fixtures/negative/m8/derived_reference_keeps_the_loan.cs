sealed class Box { public int Value; }

static class Program
{
    static int Main()
    {
        var box = new Box();
        ref Box a = ref box;
        ref int value = ref a.Value;
        box = new Box();
        value = 3;
        return box.Value;
    }
}
