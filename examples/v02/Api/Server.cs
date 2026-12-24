using JsonFormat;
using SafeSharp;

namespace Api;

// Each thread accepts one connection after the other and answers its requests.
internal sealed class Server : IWork<Listener>
{
    private const int MaxItem = 1_024;

    private readonly Locked<State> _state = new(new State());

    public void Run(int thread, in Listener listener)
    {
        while (!IsStopping())
        {
            using var connection = listener.Accept(out var error);
            if (connection != null)
            {
                Serve(in connection);
            }
            else if (error != IoError.TimedOut && error != IoError.Disconnected)
            {
                return;
            }
        }
    }

    private void Serve(in Connection connection)
    {
        var reader = new RequestReader();
        bool isOpen = true;
        while (isOpen)
        {
            var request = reader.Read(in connection);
            Response response;
            if (request == null)
            {
                if (reader.Status == 0)
                {
                    return;
                }

                response = Response.Error(reader.Status);
                isOpen = false;
            }
            else
            {
                response = Answer(in request);
                isOpen = request.KeepsConnection && !IsStopping();
            }

            var bytes = response.ToBytes(isOpen);
            if (!connection.Write(in bytes, 0, bytes.Length, out _))
            {
                return;
            }
        }
    }

    private Response Answer(in Request request)
    {
        string path = request.Path;
        if (path == "/health")
        {
            return request.Method == "GET" ? new Response(200, "ok\n") : Response.Error(405);
        }

        if (path == "/format")
        {
            return request.Method == "POST" ? Format(request.Body) : Response.Error(405);
        }

        if (path == "/stop")
        {
            if (request.Method != "POST")
            {
                return Response.Error(405);
            }

            var stop = new Stop();
            _state.Change(ref stop);
            return new Response(200, "stopping\n");
        }

        int id = ParseItem(path);
        if (id < 0)
        {
            return Response.Error(404);
        }

        if (request.Method == "GET")
        {
            var get = new GetItem(id);
            _state.Change(ref get);
            string? text = get.Text;
            return text == null ? Response.Error(404) : new Response(200, text);
        }

        return request.Method == "PUT" ? Put(id, request.Body) : Response.Error(405);
    }

    private Response Put(int id, string body)
    {
        if (body.Length > MaxItem)
        {
            return Response.Error(413);
        }

        var response = Format(body);
        if (response.Status != 200)
        {
            return response;
        }

        var put = new PutItem(id, response.Body);
        _state.Change(ref put);
        return put.IsStored ? response : Response.Error(404);
    }

    private static Response Format(string body)
    {
        var parser = new Parser(new Input(body));
        var value = parser.Parse();
        if (value == null)
        {
            var error = parser.Error;
            return new Response(400, $"line {error.Position.Line}, column {error.Position.Column}: {error.Message}\n");
        }

        var writer = new Writer();
        writer.Write(in value);
        return new Response(200, $"{writer.Text}\n");
    }

    // The number in /items/{number}, or -1.
    private static int ParseItem(string path)
    {
        const string prefix = "/items/";
        if (path.Length <= prefix.Length || path.Length > prefix.Length + 6 || path.Substring(0, prefix.Length) != prefix)
        {
            return -1;
        }

        int id = 0;
        for (int i = prefix.Length; i < path.Length; i++)
        {
            if (path[i] is < '0' or > '9')
            {
                return -1;
            }

            id = id * 10 + path[i] - '0';
        }

        return id;
    }

    private bool IsStopping()
    {
        var ask = new AskStopping();
        _state.Change(ref ask);
        return ask.IsStopping;
    }
}
