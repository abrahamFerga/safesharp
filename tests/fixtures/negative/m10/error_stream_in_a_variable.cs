using System;

static class Program
{
    static int Main()
    {
        var error = Console.Error;
        error.WriteLine("text");
        return 0;
    }
}
