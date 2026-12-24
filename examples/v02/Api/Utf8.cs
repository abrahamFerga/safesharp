using System.Text;

namespace Api;

internal static class Utf8
{
    // Null if the bytes are not valid UTF-8.
    public static string? Decode(in byte[] bytes, int start, int count)
    {
        var text = new StringBuilder();
        int end = start + count;
        int i = start;
        while (i < end)
        {
            int first = bytes[i];
            if (first < 0x80)
            {
                text.Append((char)first);
                i++;
                continue;
            }

            int length = first switch
            {
                >= 0xC2 and <= 0xDF => 2,
                >= 0xE0 and <= 0xEF => 3,
                >= 0xF0 and <= 0xF4 => 4,
                _ => 0,
            };
            if (length == 0 || i + length > end)
            {
                return null;
            }

            int code = first & (0x7F >> length);
            for (int j = i + 1; j < i + length; j++)
            {
                if ((bytes[j] & 0xC0) != 0x80)
                {
                    return null;
                }

                code = (code << 6) | (bytes[j] & 0x3F);
            }

            // Too long for its value, half of a surrogate pair, or behind the last character.
            if ((length == 3 && code < 0x800) || (length == 4 && code < 0x10000) || code is >= 0xD800 and <= 0xDFFF || code > 0x10FFFF)
            {
                return null;
            }

            if (code < 0x10000)
            {
                text.Append((char)code);
            }
            else
            {
                text.Append((char)(0xD800 + ((code - 0x10000) >> 10)));
                text.Append((char)(0xDC00 + ((code - 0x10000) & 0x3FF)));
            }

            i += length;
        }

        return text.ToString();
    }

    // How many bytes the text needs. Half of a surrogate pair becomes U+FFFD, as in .NET.
    public static int CountBytes(string text)
    {
        int count = 0;
        int i = 0;
        while (i < text.Length)
        {
            int code = CodeAt(text, i);
            i += code >= 0x10000 ? 2 : 1;
            count += code < 0x80 ? 1 : code < 0x800 ? 2 : code < 0x10000 ? 3 : 4;
        }

        return count;
    }

    // Returns the index behind the last byte.
    public static int Encode(string text, ref byte[] bytes, int start)
    {
        int end = start;
        int i = 0;
        while (i < text.Length)
        {
            int code = CodeAt(text, i);
            i += code >= 0x10000 ? 2 : 1;
            if (code < 0x80)
            {
                bytes[end++] = (byte)code;
                continue;
            }

            if (code < 0x800)
            {
                bytes[end++] = (byte)(0xC0 | (code >> 6));
            }
            else
            {
                if (code < 0x10000)
                {
                    bytes[end++] = (byte)(0xE0 | (code >> 12));
                }
                else
                {
                    bytes[end++] = (byte)(0xF0 | (code >> 18));
                    bytes[end++] = (byte)(0x80 | ((code >> 12) & 0x3F));
                }

                bytes[end++] = (byte)(0x80 | ((code >> 6) & 0x3F));
            }

            bytes[end++] = (byte)(0x80 | (code & 0x3F));
        }

        return end;
    }

    private static int CodeAt(string text, int index)
    {
        char c = text[index];
        if (c is < '\uD800' or > '\uDFFF')
        {
            return c;
        }

        return c <= '\uDBFF' && index + 1 < text.Length && text[index + 1] is >= '\uDC00' and <= '\uDFFF'
            ? 0x10000 + ((c - 0xD800) << 10) + (text[index + 1] - 0xDC00)
            : 0xFFFD;
    }
}
