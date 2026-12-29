using System;
using SafeSharp;

// Resources that can be null, of the program and of the library: the program's Dispose runs, and a file is really closed.
sealed class Guard : IDisposable
{
    private readonly string _name;

    public Guard(string name)
    {
        _name = name;
    }

    public void Dispose()
    {
        Console.WriteLine($"end of {_name}");
    }
}

static class Program
{
    static Guard? Make(string? name) => name == null ? null : new Guard(name);

    static int Main()
    {
        using (var first = Make("one"))
        {
            Console.WriteLine(first == null);
        }

        using (var none = Make(null))
        {
            Console.WriteLine(none == null);
        }

        using var listener = Listener.Open(0, 10000, out _);
        if (listener == null)
        {
            return 1;
        }

        // The other side sees the end of a connection only when it is closed.
        using (var client = Connection.Open("127.0.0.1", listener.Port, 10000, out _))
        {
            Console.WriteLine(client != null);
        }

        using var guard = Make("the server");
        using var server = listener.Accept(out _);
        if (server == null)
        {
            return 2;
        }

        var buffer = new byte[4];
        int count = server.Read(ref buffer, 0, 4, out var error);
        Console.WriteLine($"{count} {error == IoError.None} {guard != null}");
        return 0;
    }
}
