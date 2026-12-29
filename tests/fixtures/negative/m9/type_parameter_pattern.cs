using System;

static class Q { public static bool Has<T>(T? v) => v is { }; }

static class Program
{
    static void Main()
    {
        int? n = 3;
        Console.WriteLine(Q.Has<int?>(n));
    }
}
