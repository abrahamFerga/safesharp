enum Why { Low, High }

union U(int, bool, Why);

static class Program
{
    static int Main()
    {
        U u = 2;
        switch (u)
        {
            case int and (not 0): return 1;
            default: return 0;
        }
    }
}
