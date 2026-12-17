sealed class Box { public int Value; }
static class Program
{
    static Box Shared = new Box();
    static int Main() { return 0; }
}
