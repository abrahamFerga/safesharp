struct Cat
{
    public int Lives;
}

struct Dog
{
    public int Barks;
}

union Pet(Cat, Dog);

static class Program
{
    static int Main()
    {
        Pet pet = new Cat { Lives = 9 };
        return pet is Cat ? 1 : 0;
    }
}
