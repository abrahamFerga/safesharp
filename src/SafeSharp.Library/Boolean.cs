using SafeSharp.Library;

namespace System;

/// <summary>The members of <c>bool</c>, see ADR-0043.</summary>
public static class Boolean
{
    public static bool Parse(string value)
    {
        int parsed = Read(value);
        if (parsed < 0)
        {
            Failure.InvalidFormat();
        }

        return parsed == 1;
    }

    public static bool TryParse(string? value, out bool result)
    {
        int parsed = Read(value ?? "");
        result = parsed == 1;
        return parsed >= 0;
    }

    public static int CompareTo(bool self, bool value) => self == value ? 0 : self ? 1 : -1;

    public static bool Equals(bool self, bool obj) => self == obj;

    public static int GetHashCode(bool self) => self ? 1 : 0;

    /// <summary>1 for true, 0 for false, and -1 for anything else. White space and zero characters around the word do not matter.</summary>
    private static int Read(string text)
    {
        int start = 0;
        int end = text.Length;
        while (start < end && IsNothing(text[start]))
        {
            start++;
        }

        while (end > start && IsNothing(text[end - 1]))
        {
            end--;
        }

        return Is(text, start, end, "true") ? 1 : Is(text, start, end, "false") ? 0 : -1;
    }

    private static bool IsNothing(char value) => value == '\0' || Char.IsWhiteSpace(value);

    private static bool Is(string text, int start, int end, string word)
    {
        if (end - start != word.Length)
        {
            return false;
        }

        for (int i = 0; i < word.Length; i++)
        {
            if ((text[start + i] | 0x20) != word[i])
            {
                return false;
            }
        }

        return true;
    }
}
