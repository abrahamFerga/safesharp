using System;

static class Program
{
    static int Main()
    {
        throw new InvalidOperationException("text", null);
    }
}
