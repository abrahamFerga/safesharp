using SafeSharp;

namespace Api;

// Reads the requests of one connection. The buffer can already have a part of the next request.
internal sealed class RequestReader
{
    private const int MaxHead = 8 * 1024;
    private const int MaxBody = 1024 * 1024;

    private byte[] _buffer = new byte[MaxHead];
    private int _start;
    private int _end;

    // What to answer if Read returns null: a status of HTTP, or 0 if nobody waits for an answer.
    public int Status { get; private set; }

    public Request? Read(in Connection connection)
    {
        Status = 0;
        int headEnd = ReadHead(in connection);
        if (headEnd < 0)
        {
            return null;
        }

        // The request line: a method, a target and a version, with one space between them.
        int line = FindLineEnd(_start, headEnd);
        int first = Find(' ', _start, line);
        int second = Find(' ', first + 1, line);
        if (first == _start || second <= first + 1 || _buffer[first + 1] != '/' || !IsPlain(_start, line))
        {
            return Fail(400);
        }

        int version = second + 1;
        bool isNew = Matches(version, line, "http/1.1");
        if (!isNew && !Matches(version, line, "http/1.0"))
        {
            return Fail(line - version == 8 && Matches(version, version + 5, "http/") ? 505 : 400);
        }

        string method = TextOf(_start, first);
        string path = TextOf(first + 1, second);
        bool keepsConnection = isNew;
        int length = -1;
        int next = line + 2;
        while (next < headEnd)
        {
            int end = FindLineEnd(next, headEnd);
            int colon = Find(':', next, end);
            if (colon == next || colon == end || !IsName(next, colon))
            {
                return Fail(400);
            }

            int value = colon + 1;
            int valueEnd = end;
            while (value < valueEnd && IsSpace(_buffer[value]))
            {
                value++;
            }

            while (valueEnd > value && IsSpace(_buffer[valueEnd - 1]))
            {
                valueEnd--;
            }

            if (Matches(next, colon, "content-length"))
            {
                int given = ParseLength(value, valueEnd);
                if (given < 0 || (length >= 0 && length != given))
                {
                    return Fail(400);
                }

                length = given;
            }
            else if (Matches(next, colon, "transfer-encoding"))
            {
                return Fail(501);
            }
            else if (Matches(next, colon, "connection") && Matches(value, valueEnd, "close"))
            {
                keepsConnection = false;
            }

            next = end + 2;
        }

        if (length > MaxBody)
        {
            return Fail(413);
        }

        _start = headEnd + 2;
        string? body = ReadBody(in connection, length < 0 ? 0 : length);
        return body == null ? null : new Request(method, path, body, keepsConnection);
    }

    // Returns the index of the empty line behind the headers, or -1.
    private int ReadHead(in Connection connection)
    {
        MoveToFront();
        int searched = 0;
        while (true)
        {
            for (int i = searched; i + 3 < _end; i++)
            {
                if (_buffer[i] == '\r' && _buffer[i + 1] == '\n' && _buffer[i + 2] == '\r' && _buffer[i + 3] == '\n')
                {
                    return i + 2;
                }
            }

            searched = _end > 3 ? _end - 3 : 0;
            if (_end >= MaxHead)
            {
                Status = 431;
                return -1;
            }

            if (!ReadMore(in connection))
            {
                return -1;
            }
        }
    }

    private string? ReadBody(in Connection connection, int length)
    {
        if (_start + length > _buffer.Length)
        {
            var larger = new byte[_start + length];
            for (int i = _start; i < _end; i++)
            {
                larger[i] = _buffer[i];
            }

            _buffer = larger;
        }

        while (_end - _start < length)
        {
            if (!ReadMore(in connection))
            {
                return null;
            }
        }

        string? body = Utf8.Decode(in _buffer, _start, length);
        _start += length;
        if (body == null)
        {
            Status = 400;
        }

        return body;
    }

    // Returns false if the connection has ended or the client is too slow.
    private bool ReadMore(in Connection connection)
    {
        int free = _buffer.Length - _end;
        int count = connection.Read(ref _buffer, _end, free, out var error);
        _end += count;
        if (count == 0 && _end > _start)
        {
            Status = error == IoError.TimedOut ? 408 : 400;
        }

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

    private Request? Fail(int status)
    {
        Status = status;
        return null;
    }

    // Returns the end if there is none.
    private int Find(char c, int start, int end)
    {
        for (int i = start; i < end; i++)
        {
            if (_buffer[i] == c)
            {
                return i;
            }
        }

        return end;
    }

    // There is one, because the head ends with an empty line.
    private int FindLineEnd(int start, int end)
    {
        int i = start;
        while (i < end && !(_buffer[i] == '\r' && _buffer[i + 1] == '\n'))
        {
            i++;
        }

        return i;
    }

    // Compares without regard to upper and lower case.
    private bool Matches(int start, int end, string lower)
    {
        if (end - start != lower.Length)
        {
            return false;
        }

        for (int i = 0; i < lower.Length; i++)
        {
            int c = _buffer[start + i];
            if (c != lower[i] && (c is < 'A' or > 'Z' || c + 32 != lower[i]))
            {
                return false;
            }
        }

        return true;
    }

    // -1 if this is not a number. A number that is too large stays too large.
    private int ParseLength(int start, int end)
    {
        if (start == end)
        {
            return -1;
        }

        int length = 0;
        for (int i = start; i < end; i++)
        {
            if (_buffer[i] is < (byte)'0' or > (byte)'9')
            {
                return -1;
            }

            length = length > MaxBody ? length : length * 10 + _buffer[i] - '0';
        }

        return length;
    }

    private bool IsPlain(int start, int end)
    {
        for (int i = start; i < end; i++)
        {
            if (_buffer[i] is < (byte)' ' or > (byte)'~')
            {
                return false;
            }
        }

        return true;
    }

    private bool IsName(int start, int end)
    {
        return IsPlain(start, end) && Find(' ', start, end) == end;
    }

    private static bool IsSpace(byte b)
    {
        return b is (byte)' ' or (byte)'\t';
    }

    private string TextOf(int start, int end)
    {
        return Utf8.Decode(in _buffer, start, end - start) ?? "";
    }
}
