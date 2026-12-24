using SafeSharp;

struct Next : IAttempt<int>
{
    public int Attempts;

    public bool CanChange(in int value)
    {
        Attempts++;
        return value > 3;
    }

    public void Change(ref int value)
    {
        value = 0;
    }
}

static class Program
{
    static int Main() => 0;
}
