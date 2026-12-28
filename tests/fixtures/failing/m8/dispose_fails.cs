using System;

sealed class Guard : IDisposable
{
    private readonly int[] _items = new int[2];
    public int Next;

    public void Dispose()
    {
        Console.WriteLine($"closing {Next}");
        _items[Next] = 1;
    }
}

static class Program
{
    static int Use(int next)
    {
        using var guard = new Guard { Next = next };
        return guard.Next;
    }

    static void Main()
    {
        for (int i = 0; i < 3; i++)
        {
            Console.WriteLine(Use(i));
        }
    }
}
