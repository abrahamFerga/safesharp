enum Color
{
    Red,
    Green,
}

static class Program
{
    static int Main()
    {
        var color = Color.Red;
        color += 1;
        return 0;
    }
}
