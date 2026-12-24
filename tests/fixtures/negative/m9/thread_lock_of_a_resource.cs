using System;
using SafeSharp;

static class Program
{
    static int Main()
    {
        using var listener = Listener.Open(0, 1, out _);
        if (listener == null)
        {
            return 1;
        }

        var connection = listener.Accept(out _);
        if (connection == null)
        {
            return 1;
        }

        Console.WriteLine(new Locked<Connection>(connection) == null);
        return 0;
    }
}
