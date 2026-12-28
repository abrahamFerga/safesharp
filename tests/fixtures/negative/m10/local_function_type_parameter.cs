static class Program
{
    static int Main() => Outer(5);

    static int Outer<T>(T value) where T : unmanaged
    {
        return Inner();

        static int Inner()
        {
            T other = default;
            return 1;
        }
    }
}
