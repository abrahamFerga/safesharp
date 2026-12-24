using System;

namespace SafeSharp.Library;

/// <summary>What differs between the systems for a file, see ADR-0036.</summary>
internal static class Paths
{
    public static bool IsWindows() => Environment.NewLine.Length == 2;

    /// <summary>The bytes of a path, with a character of zero at the end, so that it means the same file as for .NET. Null if none can have this path.</summary>
    public static byte[]? ForSystem(string path)
    {
        for (int i = 0; i < path.Length; i++)
        {
            if (path[i] == '\0')
            {
                return null;
            }
        }

        if (path.Length == 0)
        {
            return null;
        }

        if (!IsWindows())
        {
            return Normalize(path);
        }

        var bytes = new byte[(path.Length * 2) + 2];
        for (int i = 0; i < path.Length; i++)
        {
            bytes[i * 2] = (byte)path[i];
            bytes[(i * 2) + 1] = (byte)(path[i] >> 8);
        }

        return bytes;
    }

    /// <summary>
    /// Path.GetFullPath of .NET removes these parts from the text before Linux sees it: ".", "..", and a "/" after another. Linux would
    /// look for the folder before "..", and follow it if it is a link. The path stays relative if it is.
    /// </summary>
    private static byte[] Normalize(string path)
    {
        var text = new char[path.Length + 2];
        bool isRooted = path[0] == '/';
        int length = 0;
        int kept = 0; // Up to here there are only "..", which nothing removes.
        int next = 0;
        while (next < path.Length)
        {
            int start = next;
            while (next < path.Length && path[next] != '/')
            {
                next++;
            }

            int size = next - start;
            next++;
            bool isParent = size == 2 && path[start] == '.' && path[start + 1] == '.';
            if (size == 0 || (size == 1 && path[start] == '.') || (isParent && isRooted && length == 0))
            {
                continue;
            }

            if (isParent && length > kept)
            {
                while (length > kept && text[length - 1] != '/')
                {
                    length--;
                }

                if (length > kept)
                {
                    length--;
                }

                continue;
            }

            if (isRooted || length > 0)
            {
                text[length++] = '/';
            }

            for (int i = 0; i < size; i++)
            {
                text[length++] = path[start + i];
            }

            if (isParent)
            {
                kept = length;
            }
        }

        if (length == 0)
        {
            text[length++] = isRooted ? '/' : '.';
        }
        else if (path[path.Length - 1] == '/')
        {
            text[length++] = '/';
        }

        return Encode(in text, length);
    }

    /// <summary>In UTF-8. As in .NET, half of a surrogate pair becomes U+FFFD.</summary>
    private static byte[] Encode(in char[] text, int length)
    {
        var bytes = new byte[(length * 3) + 2];
        int end = 0;
        for (int i = 0; i < length; i++)
        {
            int code = text[i];
            if (code >= 0xD800 && code < 0xDC00 && i + 1 < length && text[i + 1] >= 0xDC00 && text[i + 1] < 0xE000)
            {
                i++;
                code = 0x10000 + ((code - 0xD800) << 10) + (text[i] - 0xDC00);
                bytes[end++] = (byte)(0xF0 | (code >> 18));
                bytes[end++] = (byte)(0x80 | ((code >> 12) & 0x3F));
                bytes[end++] = (byte)(0x80 | ((code >> 6) & 0x3F));
                bytes[end++] = (byte)(0x80 | (code & 0x3F));
                continue;
            }

            if (code >= 0xD800 && code < 0xE000)
            {
                code = 0xFFFD;
            }

            if (code < 0x80)
            {
                bytes[end++] = (byte)code;
            }
            else if (code < 0x800)
            {
                bytes[end++] = (byte)(0xC0 | (code >> 6));
                bytes[end++] = (byte)(0x80 | (code & 0x3F));
            }
            else
            {
                bytes[end++] = (byte)(0xE0 | (code >> 12));
                bytes[end++] = (byte)(0x80 | ((code >> 6) & 0x3F));
                bytes[end++] = (byte)(0x80 | (code & 0x3F));
            }
        }

        return bytes;
    }

    /// <summary>What an error code of the system means.</summary>
    public static IoError ErrorOf(long code)
    {
        if (IsWindows())
        {
            switch (code)
            {
                case 2: // ERROR_FILE_NOT_FOUND
                case 3: // ERROR_PATH_NOT_FOUND
                    return IoError.NotFound;
                case 5: // ERROR_ACCESS_DENIED
                    return IoError.AccessDenied;
                case 32: // ERROR_SHARING_VIOLATION
                case 33: // ERROR_LOCK_VIOLATION
                    return IoError.AlreadyInUse;
                case 109: // ERROR_BROKEN_PIPE
                case 232: // ERROR_NO_DATA
                    return IoError.Disconnected;
                default:
                    return IoError.Other;
            }
        }

        switch (code)
        {
            case 2: // ENOENT
            case 20: // ENOTDIR
                return IoError.NotFound;
            case 1: // EPERM
            case 9: // EBADF
            case 13: // EACCES
            case 21: // EISDIR
                return IoError.AccessDenied;
            case 11: // EWOULDBLOCK
                return IoError.AlreadyInUse;
            case 32: // EPIPE
            case 104: // ECONNRESET
                return IoError.Disconnected;
            default:
                return IoError.Other;
        }
    }
}
