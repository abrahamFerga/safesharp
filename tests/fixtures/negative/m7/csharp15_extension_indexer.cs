static class Extensions
{
    extension(int value)
    {
        public int this[int bit]
        {
            get { return (value >> bit) & 1; }
        }
    }
}

static class Program
{
    static int Main()
    {
        return 5[2];
    }
}
