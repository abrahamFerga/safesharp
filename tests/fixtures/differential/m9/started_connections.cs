using System;
using SafeSharp;

// Each started thread opens a connection of its own and closes it with 'using'. A resource cannot be a part of a job.
sealed class Client : IJob
{
    private readonly Shared<Channel<int>> _answers;
    private readonly int _port;
    private readonly byte _number;

    public Client(Shared<Channel<int>> answers, int port, byte number)
    {
        _answers = answers;
        _port = port;
        _number = number;
    }

    public void Run()
    {
        using var connection = Connection.Open("127.0.0.1", _port, 10000, out _);
        if (connection == null)
        {
            _answers.Value.Send(-1);
            return;
        }

        var buffer = new byte[] { _number };
        if (!connection.Write(in buffer, 0, 1, out _) || connection.Read(ref buffer, 0, 1, out _) != 1)
        {
            _answers.Value.Send(-2);
            return;
        }

        _answers.Value.Send(buffer[0]);
    }
}

static class Program
{
    static int Main()
    {
        var answers = new Shared<Channel<int>>(new Channel<int>(3));
        using var listener = Listener.Open(0, 10000, out _);
        if (listener == null)
        {
            return 1;
        }

        using (var first = Threads.Start(new Client(answers, listener.Port, 10)))
        using (var second = Threads.Start(new Client(answers, listener.Port, 20)))
        using (var third = Threads.Start(new Client(answers, listener.Port, 30)))
        {
            for (int i = 0; i < 3; i++)
            {
                using var server = listener.Accept(out _);
                if (server == null)
                {
                    return 2;
                }

                var buffer = new byte[1];
                if (server.Read(ref buffer, 0, 1, out _) == 1)
                {
                    buffer[0]++;
                    server.Write(in buffer, 0, 1, out _);
                }

                // The end of the other side: its thread has closed the connection.
                Console.WriteLine(server.Read(ref buffer, 0, 1, out _));
            }
        }

        answers.Value.Complete();
        int sum = 0;
        while (answers.Value.Receive(out int answer))
        {
            sum += answer;
        }

        Console.WriteLine(sum);
        return 0;
    }
}
