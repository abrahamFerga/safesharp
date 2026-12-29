using SafeSharp;

struct Longer : IChange<(string, int)>
{
    public void Change(ref (string, int) content) => content.Item2++;
}

static class Program
{
    static int Main()
    {
        var locked = new Locked<(string, int)>(("text", 1));
        var longer = new Longer();
        locked.Change(ref longer);
        return 0;
    }
}
