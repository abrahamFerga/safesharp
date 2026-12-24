enum Side { Left, Right }

static class Program
{
    static int F(Side s) => s switch { Side.Left => 1, Side.Right => 2 };

    static int Main() { return 0; }
}
