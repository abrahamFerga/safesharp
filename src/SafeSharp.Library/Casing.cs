using System;

namespace SafeSharp.Library;

/// <summary>Upper and lower case of strings, as .NET has them without globalization: one character for each, also for a surrogate pair.</summary>
internal static class Casing
{
    public static string Convert(string text, bool isUpper)
    {
        int start = 0;
        while (start < text.Length && text[start] < 128 && OfAscii(text[start], isUpper) == text[start])
        {
            start++;
        }

        if (start == text.Length)
        {
            return text;
        }

        var characters = new char[text.Length];
        int position = 0;
        while (position < text.Length)
        {
            int code = CodeAt(text, position, text.Length);
            int converted = Of(code, isUpper);
            if (code > 0xFFFF)
            {
                characters[position] = (char)(0xD800 + ((converted - 0x10000) >> 10));
                characters[position + 1] = (char)(0xDC00 + ((converted - 0x10000) & 0x3FF));
                position += 2;
            }
            else
            {
                characters[position] = (char)converted;
                position++;
            }
        }

        return new string(characters);
    }

    /// <summary>Whether a string is in this position of a text that is long enough. A pair counts as one character only if all of it is there.</summary>
    public static bool AreEqual(string text, int position, string value)
    {
        int i = 0;
        while (i < value.Length)
        {
            int left = CodeAt(text, position + i, position + value.Length);
            int right = CodeAt(value, i, value.Length);
            if (left != right && Of(left, true) != Of(right, true))
            {
                return false;
            }

            i += right > 0xFFFF ? 2 : 1;
        }

        return true;
    }

    public static int Compare(string? left, string? right)
    {
        if (left == null)
        {
            return right == null ? 0 : -1;
        }

        if (right == null)
        {
            return 1;
        }

        int i = 0;
        while (i < left.Length && i < right.Length)
        {
            int a = Of(CodeAt(left, i, left.Length), true);
            int b = Of(CodeAt(right, i, right.Length), true);
            if (a != b)
            {
                return a - b;
            }

            i += a > 0xFFFF ? 2 : 1;
        }

        return left.Length - right.Length;
    }

    /// <summary>
    /// The upper case of one unit of a text. The first half of a pair is the same in both cases, so only the second one changes, and what
    /// it becomes depends on the first one.
    /// </summary>
    public static int UpperAt(string text, int index)
    {
        char value = text[index];
        if (value < 128)
        {
            return OfAscii(value, true);
        }

        if (value < 0xD800 || value > 0xDFFF)
        {
            return Of((int)value, true);
        }

        int code = value < 0xDC00 || index == 0 ? value : CodeAt(text, index - 1, index + 1);
        return code > 0xFFFF ? 0xDC00 + ((Of(code, true) - 0x10000) & 0x3FF) : value;
    }

    public static char Of(char value, bool isUpper) => value < 128 ? OfAscii(value, isUpper) : (char)Of((int)value, isUpper);

    private static char OfAscii(char value, bool isUpper) =>
        isUpper ? (value >= 'a' && value <= 'z' ? (char)(value - 32) : value) : (value >= 'A' && value <= 'Z' ? (char)(value + 32) : value);

    /// <summary>The character in a position, or both halves of a pair as one, unless the text ends between them.</summary>
    private static int CodeAt(string text, int position, int end)
    {
        char first = text[position];
        if (first < 0xD800 || first > 0xDBFF || position + 1 >= end)
        {
            return first;
        }

        char second = text[position + 1];
        return second < 0xDC00 || second > 0xDFFF ? first : 0x10000 + ((first - 0xD800) << 10) + (second - 0xDC00);
    }

    private static int Of(int code, bool isUpper)
    {
        if (code < 128)
        {
            return OfAscii((char)code, isUpper);
        }

        if (code > 0x1FFFF)
        {
            return code;
        }

        // The case of a character is in the same plane.
        string table = code > 0xFFFF ? (isUpper ? CharTables.ToUpperOfPairs : CharTables.ToLowerOfPairs) : isUpper ? CharTables.ToUpper : CharTables.ToLower;
        char low = (char)code;
        int row = Ranges.Find(table, low, 4);
        return row < 0 ? code : (code - low) | (char)(low + table[row + 3]);
    }
}
