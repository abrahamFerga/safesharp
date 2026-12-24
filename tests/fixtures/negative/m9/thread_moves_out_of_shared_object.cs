using SafeSharp;

sealed class Work
{
    public readonly int[] Numbers = new int[3];
}

struct Take : IWork<Work>
{
    private static int Keep(int[] numbers)
    {
        return numbers.Length;
    }

    public void Run(int thread, in Work shared)
    {
        _ = Keep(shared.Numbers);
    }
}

static class Program
{
    static int Main()
    {
        var work = new Work();
        var take = new Take();
        Threads.Run(2, in take, in work);
        return 0;
    }
}
