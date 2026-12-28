namespace Client;

internal sealed class Response
{
    public Response(int status, string body)
    {
        Status = status;
        Body = body;
    }

    public int Status { get; }

    public string Body { get; }
}
