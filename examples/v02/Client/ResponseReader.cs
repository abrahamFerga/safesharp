using Api;
using SafeSharp;

namespace Client;

// Reads the answers of one connection. An answer can come in any number of parts, and a part can have the start of the next
// answer. Every answer needs Content-Length: there are no chunks and no answers that last until the connection ends. An answer
// whose length could be understood in two ways is wrong, because the next one would start in the middle of something.
internal sealed class ResponseReader
{
    private const int MaxHead = 8 * 1024;
    private const int MaxBody = 1024 * 1024;

    private byte[] _buffer = new byte[MaxHead];
    private int _start;
    private int _end;

    // Why Read returned null. None if the answer was wrong.
    public IoError Error { get; private set; }

    public Response? Read(in Connection connection)
    {
        MoveToFront();
        int bodyStart = FindBody();
        while (bodyStart < 0)
        {
            if (_end == _buffer.Length || !ReadMore(in connection))
            {
                return null;
            }

            bodyStart = FindBody();
        }

        // "HTTP/1.1 200 OK", and then a line for each header.
        int status = Matches(0, "http/1.1 ") && _buffer[12] is (byte)' ' or (byte)'\r' ? ParseNumber(9, 12) : -1;
        int length = -1;
        int line = FindLineEnd(0) + 2;
        while (line < bodyStart - 2)
        {
            int end = FindLineEnd(line);
            if (Matches(line, "transfer-encoding:"))
            {
                return null;
            }

            if (Matches(line, "content-length:"))
            {
                int given = ParseLength(line + 15, end);
                if (given < 0 || (length >= 0 && length != given))
                {
                    return null;
                }

                length = given;
            }

            line = end + 2;
        }

        if (status < 0 || length < 0 || length > MaxBody)
        {
            return null;
        }

        MakeRoom(bodyStart + length);
        while (_end < bodyStart + length)
        {
            if (!ReadMore(in connection))
            {
                return null;
            }
        }

        string? body = Utf8.Decode(in _buffer, bodyStart, length);
        _start = bodyStart + length;
        return body == null ? null : new Response(status, body);
    }

    private bool ReadMore(in Connection connection)
    {
        int free = _buffer.Length - _end;
        int count = connection.Read(ref _buffer, _end, free, out var error);
        _end += count;
        Error = count == 0 && error == IoError.None ? IoError.Disconnected : error;
        return count > 0;
    }

    private void MoveToFront()
    {
        for (int i = _start; i < _end; i++)
        {
            _buffer[i - _start] = _buffer[i];
        }

        _end -= _start;
        _start = 0;
    }

    private void MakeRoom(int size)
    {
        if (size <= _buffer.Length)
        {
            return;
        }

        var larger = new byte[size];
        for (int i = 0; i < _end; i++)
        {
            larger[i] = _buffer[i];
        }

        _buffer = larger;
    }

    // The index behind the empty line, or -1 if it has not come yet.
    private int FindBody()
    {
        for (int i = 0; i + 3 < _end; i++)
        {
            if (_buffer[i] == '\r' && _buffer[i + 1] == '\n' && _buffer[i + 2] == '\r' && _buffer[i + 3] == '\n')
            {
                return i + 4;
            }
        }

        return -1;
    }

    // There is one, because the head ends with an empty line.
    private int FindLineEnd(int start)
    {
        int i = start;
        while (_buffer[i] != '\r' || _buffer[i + 1] != '\n')
        {
            i++;
        }

        return i;
    }

    // Compares without regard to upper and lower case.
    private bool Matches(int start, string lower)
    {
        for (int i = 0; i < lower.Length; i++)
        {
            int c = start + i < _end ? _buffer[start + i] : 0;
            if (c != lower[i] && (c is < 'A' or > 'Z' || c + 32 != lower[i]))
            {
                return false;
            }
        }

        return true;
    }

    // The number of a header, with any white space around it.
    private int ParseLength(int start, int end)
    {
        int first = start;
        int last = end;
        while (first < last && _buffer[first] is (byte)' ' or (byte)'\t')
        {
            first++;
        }

        while (last > first && _buffer[last - 1] is (byte)' ' or (byte)'\t')
        {
            last--;
        }

        return ParseNumber(first, last);
    }

    // -1 if this is no number from 0 to 99,999,999.
    private int ParseNumber(int start, int end)
    {
        if (end <= start || end - start > 8)
        {
            return -1;
        }

        int number = 0;
        for (int i = start; i < end; i++)
        {
            if (_buffer[i] is < (byte)'0' or > (byte)'9')
            {
                return -1;
            }

            number = number * 10 + _buffer[i] - '0';
        }

        return number;
    }
}
