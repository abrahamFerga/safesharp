static class Program
{
    static void Add(scoped ref int target, int amount) { target = target + amount; }

    static int Main()
    {
        int x = 1;
        ref readonly int r = ref x;
        int y = r;
        Add(ref x, y);
        return x;
    }
}
