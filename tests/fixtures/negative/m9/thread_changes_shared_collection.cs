using System.Collections.Generic;
using SafeSharp;

struct Fill : IWork<List<int>>
{
    public void Run(int thread, in List<int> shared)
    {
        shared.Add(thread);
    }
}

static class Program
{
    static int Main()
    {
        var numbers = new List<int>();
        var fill = new Fill();
        Threads.Run(4, in fill, in numbers);
        return numbers.Count;
    }
}
