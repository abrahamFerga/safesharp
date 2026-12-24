namespace Api;

internal sealed class Request
{
    public Request(string method, string path, string body, bool keepsConnection)
    {
        Method = method;
        Path = path;
        Body = body;
        KeepsConnection = keepsConnection;
    }

    public string Method { get; }

    public string Path { get; }

    public string Body { get; }

    // Whether the client may send another request on the same connection.
    public bool KeepsConnection { get; }
}
