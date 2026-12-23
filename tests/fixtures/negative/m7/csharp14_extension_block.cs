static class Extensions
{
    extension(int value)
    {
        public int Twice()
        {
            return value * 2;
        }
    }
}

static class Program
{
    static int Main()
    {
        return 21.Twice();
    }
}
