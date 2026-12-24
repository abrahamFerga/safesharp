enum Why { Low, High }

union U(int, bool, Why);

static class Program
{
    static int F(U u) => u is int and 1 ? 1 : 2;

    static int Main() => F(5);
}
