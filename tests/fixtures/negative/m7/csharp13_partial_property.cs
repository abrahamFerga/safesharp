sealed partial class Box
{
    public partial int Size { get; }
}

sealed partial class Box
{
    public partial int Size { get { return 4; } }
}

static class Program
{
    static int Main()
    {
        Box box = new Box();
        return box.Size;
    }
}
