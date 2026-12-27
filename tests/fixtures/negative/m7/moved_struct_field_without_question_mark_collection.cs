using System.Collections.Generic;

struct Slot
{
    public List<int> Content;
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
