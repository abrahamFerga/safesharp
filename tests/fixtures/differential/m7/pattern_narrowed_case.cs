union Two<T>(T, int) where T : unmanaged;

static class Program
{
    static int F<T>(Two<T> t) where T : unmanaged => t is T and not int ? 1 : t is int ? 2 : 3;

    static int Main() => F(new Two<bool>(true)) * 10 + F(new Two<bool>(5));
}
