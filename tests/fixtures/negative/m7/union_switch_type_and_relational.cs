enum Why { Low, High }

union U(int, bool, Why);

static class Program
{
    static int F(U u) => u switch { int and >= 0 => 1, bool => 2, Why => 3 };

    static int Main() => F(5);
}
