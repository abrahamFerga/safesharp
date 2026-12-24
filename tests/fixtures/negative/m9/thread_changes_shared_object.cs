using SafeSharp;

sealed class Total
{
    public int Value;
}

struct Add : IWork<Total>
{
    public void Run(int thread, in Total shared)
    {
        shared.Value++;
    }
}

static class Program
{
    static int Main()
    {
        var total = new Total();
        var add = new Add();
        Threads.Run(4, in add, in total);
        return total.Value;
    }
}
