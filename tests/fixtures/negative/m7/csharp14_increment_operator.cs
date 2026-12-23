sealed class Steps
{
    public int Count;

    public void operator ++()
    {
        Count = Count + 1;
    }
}

static class Program
{
    static int Main()
    {
        Steps steps = new Steps();
        return steps.Count;
    }
}
