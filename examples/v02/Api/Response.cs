namespace Api;

internal readonly struct Response
{
    private readonly string? _body;

    public Response(int status, string body)
    {
        Status = status;
        _body = body;
    }

    public int Status { get; }

    public string Body => _body ?? "";

    public static Response Error(int status)
    {
        return new Response(status, $"{ReasonOf(status)}\n");
    }

    public byte[] ToBytes(bool keepsConnection)
    {
        string head = $"HTTP/1.1 {Status} {ReasonOf(Status)}\r\nContent-Type: text/plain; charset=utf-8\r\nContent-Length: {Utf8.CountBytes(Body)}\r\n"
            + (keepsConnection ? "\r\n" : "Connection: close\r\n\r\n");
        var bytes = new byte[Utf8.CountBytes(head) + Utf8.CountBytes(Body)];
        int end = Utf8.Encode(head, ref bytes, 0);
        Utf8.Encode(Body, ref bytes, end);
        return bytes;
    }

    private static string ReasonOf(int status)
    {
        return status switch
        {
            200 => "OK",
            400 => "Bad Request",
            404 => "Not Found",
            405 => "Method Not Allowed",
            408 => "Request Timeout",
            413 => "Content Too Large",
            431 => "Request Header Fields Too Large",
            501 => "Not Implemented",
            505 => "HTTP Version Not Supported",
            _ => "Error",
        };
    }
}
