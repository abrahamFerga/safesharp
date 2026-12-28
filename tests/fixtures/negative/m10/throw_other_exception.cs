using System;

static class Program
{
    static int Main()
    {
        throw new OperationCanceledException("text");
    }
}
