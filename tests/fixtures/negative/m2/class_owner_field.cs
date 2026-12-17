sealed class Box { public int Value; }
sealed class Pair { public Box First = new Box(); }
static class Program
{
    static int Main() { return 0; }
}
