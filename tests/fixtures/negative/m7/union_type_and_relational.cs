enum Why { Low, High }

union U(int, bool, Why);

static class Program
{
    static int F(U u) => u is int and > 3 ? 1 : 2;

    static int Main() => F(5);
}
