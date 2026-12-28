using Api;

namespace Client;

internal sealed class Request
{
    private readonly string _method;
    private readonly string _path;
    private readonly string _body;

    private Request(string method, string path, string body)
    {
        _method = method;
        _path = path;
        _body = body;
    }

    // Null if there is no path.
    public static Request? Parse(string line)
    {
        int first = FindSpace(line, 0);
        int second = FindSpace(line, first + 1);
        if (first == 0 || first + 1 >= line.Length || line[first + 1] != '/')
        {
            return null;
        }

        string body = second < line.Length ? line.Substring(second + 1) : "";
        return new Request(line.Substring(0, first), line.Substring(first + 1, second - first - 1), body);
    }

    public byte[] ToBytes(string host)
    {
        string head = $"{_method} {_path} HTTP/1.1\r\nHost: {host}\r\nContent-Length: {Utf8.CountBytes(_body)}\r\n\r\n";
        var bytes = new byte[Utf8.CountBytes(head) + Utf8.CountBytes(_body)];
        int end = Utf8.Encode(head, ref bytes, 0);
        Utf8.Encode(_body, ref bytes, end);
        return bytes;
    }

    // Returns the length of the text if there is none.
    private static int FindSpace(string text, int start)
    {
        int i = start;
        while (i < text.Length && text[i] != ' ')
        {
            i++;
        }

        return i < text.Length ? i : text.Length;
    }
}
