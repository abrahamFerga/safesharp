sealed class Box { }
static class Program
{
    static void Make(out Box box) { box = new Box(); }
    static int Main() { Make(out var box); return 0; }
}
