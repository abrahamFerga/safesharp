enum Color { Red }

static class Program
{
    static int Main()
    {
        var a = new Color[1];
        return a == a ? 1 : 0;
    }
}
