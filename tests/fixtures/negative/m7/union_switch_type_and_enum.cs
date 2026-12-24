enum Why { Low, High }

union U(int, bool, Why);

static class Program
{
    static int F(U u) => u switch { Why and Why.High => 1, _ => 2 };

    static int Main() => F(5);
}
