static class Program
{
    static int F<T>(T x)
    {
        switch (x)
        {
            default:
                return 2;
        }
    }

    static int Main() => F(1);
}
