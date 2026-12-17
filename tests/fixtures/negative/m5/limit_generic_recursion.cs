struct Wrap<T> where T : unmanaged { public T Value; }
static class Program
{
    static int F<T>(int n) where T : unmanaged => n == 0 ? 0 : F<Wrap<T>>(n - 1);
    static int Main() => F<int>(3);
}
