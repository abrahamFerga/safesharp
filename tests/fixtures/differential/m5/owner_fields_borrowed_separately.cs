sealed class Inner { public int X = 1; public int Y = 2; }
sealed class Outer { public Inner Left = new Inner(); public Inner Right = new Inner(); public int Plain = 5; }

static class Program
{
    static void Swap(ref int a, ref int b) { int t = a; a = b; b = t; }
    static void Mix(ref Inner a, in Inner b, ref int c) { a.X += b.Y + c; c = b.X; }

    static int Main()
    {
        var o = new Outer();
        Swap(ref o.Left.X, ref o.Left.Y);
        Swap(ref o.Left.X, ref o.Plain);
        Mix(ref o.Left, in o.Right, ref o.Plain);
        ref int x = ref o.Right.X;
        x = o.Right.Y + o.Left.X + o.Plain;
        o.Right.Y = x;
        return o.Right.Y;
    }
}
