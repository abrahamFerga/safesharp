using System;
using SafeSharp;

internal sealed class Work : IWork<Connection>
{
    public void Run(int thread, in Connection connection) { }
}

static class Program
{
    static int Main()
    {
        using var connection = Connection.Open("127.0.0.1", 80, 1000, out _);
        if (connection != null)
        {
            var work = new Work();
            Threads.Run(2, in work, in connection);
        }

        return 0;
    }
}
