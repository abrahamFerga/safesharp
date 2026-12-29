static class Program
{
    delegate int F(int x);

    static void Main()
    {
        F f = x => x;
        f(1);
    }
}
