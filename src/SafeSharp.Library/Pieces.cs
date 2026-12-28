using System;
using System.Collections.Generic;

namespace SafeSharp.Library;

/// <summary>Texts from several strings, and several strings from a text. See ADR-0043.</summary>
internal static class Pieces
{
    /// <summary>The longest string of .NET.</summary>
    private const int MaxLength = 1_073_741_791;

    /// <summary>An array for a text that is created next.</summary>
    public static char[] NewCharacters(long length)
    {
        if (length > MaxLength)
        {
            return String.ToCharArray(new string(' ', int.MaxValue)); // Fails as a string of this length does.
        }

        return new char[(int)length];
    }

    public static void Append(ref char[] characters, ref int position, string text, int start, int count)
    {
        for (int i = 0; i < count; i++)
        {
            characters[position + i] = text[start + i];
        }

        position += count;
    }

    /// <param name="separator">Nothing separates if it is empty.</param>
    public static string[] Split(string text, string separator, int count, StringSplitOptions options)
    {
        if (count < 0)
        {
            Failure.ArgumentOutOfRange();
        }

        if ((options & ~(StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)) != StringSplitOptions.None)
        {
            Failure.InvalidArgument();
        }

        var none = new string[0];
        if (count == 0)
        {
            return none;
        }

        string between = count == 1 ? "" : separator;
        var pieces = Values.NewTexts(Read(text, between, count, options, ref none, false));
        Read(text, between, count, options, ref pieces, true);
        return pieces;
    }

    /// <summary>Counts the pieces, and stores them if the array is there for them.</summary>
    private static int Read(string text, string separator, int count, StringSplitOptions options, ref string[] pieces, bool stores)
    {
        bool trims = (options & StringSplitOptions.TrimEntries) != StringSplitOptions.None;
        bool removes = (options & StringSplitOptions.RemoveEmptyEntries) != StringSplitOptions.None;
        int found = 0;
        int start = 0;
        while (true)
        {
            // The last piece has everything that is left, except for empty pieces before it that are removed.
            bool isLast = found == count - 1;
            int end = separator.Length == 0 || (isLast && !removes) ? -1 : String.IndexOf(text, separator, start);
            if (isLast && end >= 0 && !IsEmpty(text, start, end, trims))
            {
                end = -1;
            }

            int next = end < 0 ? text.Length : end;
            if (!(removes && IsEmpty(text, start, next, trims)))
            {
                if (stores)
                {
                    string piece = text.Substring(start, next - start);
                    pieces[found] = trims ? String.Trim(piece) : piece;
                }

                found++;
            }

            if (end < 0)
            {
                return found;
            }

            start = end + separator.Length;
        }
    }

    private static bool IsEmpty(string text, int start, int end, bool trims)
    {
        while (trims && start < end && Char.IsWhiteSpace(text[start]))
        {
            start++;
        }

        return start == end;
    }

    /// <summary>For an array in which every element is a string. C# has only one method for both.</summary>
    public static string JoinPresent(string? separator, in string[] value)
    {
        string between = separator ?? "";
        long length = value.Length == 0 ? 0 : (long)between.Length * (value.Length - 1);
        for (int i = 0; i < value.Length; i++)
        {
            length += value[i].Length;
        }

        var characters = NewCharacters(length);
        int position = 0;
        for (int i = 0; i < value.Length; i++)
        {
            if (i > 0)
            {
                Append(ref characters, ref position, between, 0, between.Length);
            }

            Append(ref characters, ref position, value[i], 0, value[i].Length);
        }

        return new string(characters);
    }

    public static string Join(string? separator, in string?[] value)
    {
        string between = separator ?? "";
        long length = value.Length == 0 ? 0 : (long)between.Length * (value.Length - 1);
        for (int i = 0; i < value.Length; i++)
        {
            string text = value[i] ?? "";
            length += text.Length;
        }

        var characters = NewCharacters(length);
        int position = 0;
        for (int i = 0; i < value.Length; i++)
        {
            if (i > 0)
            {
                Append(ref characters, ref position, between, 0, between.Length);
            }

            string text = value[i] ?? "";
            Append(ref characters, ref position, text, 0, text.Length);
        }

        return new string(characters);
    }

    public static string JoinPresentList(string? separator, in List<string> values)
    {
        string between = separator ?? "";
        long length = values.Count == 0 ? 0 : (long)between.Length * (values.Count - 1);
        for (int i = 0; i < values.Count; i++)
        {
            length += values[i].Length;
        }

        var characters = NewCharacters(length);
        int position = 0;
        for (int i = 0; i < values.Count; i++)
        {
            if (i > 0)
            {
                Append(ref characters, ref position, between, 0, between.Length);
            }

            Append(ref characters, ref position, values[i], 0, values[i].Length);
        }

        return new string(characters);
    }

    public static string JoinList(string? separator, in List<string?> values)
    {
        string between = separator ?? "";
        long length = values.Count == 0 ? 0 : (long)between.Length * (values.Count - 1);
        for (int i = 0; i < values.Count; i++)
        {
            string text = values[i] ?? "";
            length += text.Length;
        }

        var characters = NewCharacters(length);
        int position = 0;
        for (int i = 0; i < values.Count; i++)
        {
            if (i > 0)
            {
                Append(ref characters, ref position, between, 0, between.Length);
            }

            string text = values[i] ?? "";
            Append(ref characters, ref position, text, 0, text.Length);
        }

        return new string(characters);
    }
}
