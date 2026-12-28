using System;

static class Program
{
    static void Main()
    {
        int? n = null;
        throw new InvalidOperationException($"{n}");
    }
}
