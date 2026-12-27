struct Slot
{
    public int[] Content;
    public int Count;
}

static class Program
{
    static int Main()
    {
        Slot slot = default;
        return slot.Count;
    }
}
