sealed class Mixed
{
    public bool First;
    public int Second;
    internal bool Third, Fourth;
    public int Fifth;
}

static class Program
{
    static int Main()
    {
        int i = 0;
        while (i < 200)
        {
            var m = new Mixed();
            if (m.First || m.Second != 0 || m.Third || m.Fourth || m.Fifth != 0) return 1;
            m.First = true;
            m.Second = -1;
            m.Third = true;
            m.Fourth = true;
            m.Fifth = -2147483648;
            i = i + 1;
        }
        return 0;
    }
}
