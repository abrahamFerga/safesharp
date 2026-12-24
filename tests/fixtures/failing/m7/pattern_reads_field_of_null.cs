using System;

sealed class O { public string? S; }

static class Program
{
    static int Main()
    {
        Console.WriteLine("before");
        O? o = null;
        return o!.S is null or not null ? 3 : 4;
    }
}
