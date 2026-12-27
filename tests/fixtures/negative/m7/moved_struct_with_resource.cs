using SafeSharp;

struct Slot
{
    public FileReader? File;
    public int Count;
}

static class Program
{
    static int Main()
    {
        return new Slot().Count;
    }
}
