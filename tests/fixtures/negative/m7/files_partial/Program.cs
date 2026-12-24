sealed partial class Box { public int Other; }

static class Program
{
    static int Main() => new Box().Value;
}
