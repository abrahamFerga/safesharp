using SafeSharp.Library;

namespace System;

/// <summary>
/// The members of strings, see ADR-0043. The parameter self stands for the object of a method. Members that use the culture are
/// ordinal, as in .NET without globalization. The compiler implements the members of ADR-0027.
/// </summary>
public static class String
{
    public static bool StartsWith(string self, char value) => self.Length > 0 && self[0] == value;

    public static bool StartsWith(string self, string value) => HasAt(self, value, 0);

    public static bool StartsWith(string self, string value, StringComparison comparisonType) => HasAt(self, value, 0, IgnoresCase(comparisonType));

    public static bool EndsWith(string self, char value) => self.Length > 0 && self[self.Length - 1] == value;

    public static bool EndsWith(string self, string value) => HasAt(self, value, self.Length - value.Length);

    public static bool EndsWith(string self, string value, StringComparison comparisonType) =>
        HasAt(self, value, self.Length - value.Length, IgnoresCase(comparisonType));

    public static bool Contains(string self, char value) => IndexOf(self, value) >= 0;

    public static bool Contains(string self, string value) => IndexOf(self, value) >= 0;

    public static bool Contains(string self, string value, StringComparison comparisonType) => IndexOf(self, value, comparisonType) >= 0;

    public static int IndexOf(string self, char value) => IndexOf(self, value, 0, self.Length);

    public static int IndexOf(string self, char value, int startIndex) => IndexOf(self, value, startIndex, self.Length - startIndex);

    public static int IndexOf(string self, char value, int startIndex, int count)
    {
        CheckRange(self, startIndex, count);
        for (int i = startIndex; i < startIndex + count; i++)
        {
            if (self[i] == value)
            {
                return i;
            }
        }

        return -1;
    }

    public static int IndexOf(string self, string value) => Find(self, value, 0, self.Length, false);

    public static int IndexOf(string self, string value, int startIndex) => IndexOf(self, value, startIndex, self.Length - startIndex);

    public static int IndexOf(string self, string value, int startIndex, int count)
    {
        CheckRange(self, startIndex, count);
        return Find(self, value, startIndex, count, false);
    }

    public static int IndexOf(string self, string value, StringComparison comparisonType) => Find(self, value, 0, self.Length, IgnoresCase(comparisonType));

    public static int IndexOf(string self, string value, int startIndex, StringComparison comparisonType)
    {
        bool ignoresCase = IgnoresCase(comparisonType);
        CheckRange(self, startIndex, self.Length - startIndex);
        return Find(self, value, startIndex, self.Length - startIndex, ignoresCase);
    }

    public static int LastIndexOf(string self, char value) => LastIndexOf(self, value, self.Length - 1);

    public static int LastIndexOf(string self, char value, int startIndex)
    {
        if (self.Length == 0)
        {
            return -1; // Whatever the start is.
        }

        if (startIndex < 0 || startIndex >= self.Length)
        {
            Failure.ArgumentOutOfRange();
        }

        int index = startIndex;
        while (index >= 0 && self[index] != value)
        {
            index--;
        }

        return index;
    }

    public static int LastIndexOf(string self, string value) => FindLast(self, value, self.Length - 1, false);

    public static int LastIndexOf(string self, string value, int startIndex) => FindLast(self, value, startIndex, false);

    public static int LastIndexOf(string self, string value, StringComparison comparisonType) =>
        FindLast(self, value, self.Length - 1, IgnoresCase(comparisonType));

    public static int LastIndexOf(string self, string value, int startIndex, StringComparison comparisonType) =>
        FindLast(self, value, startIndex, IgnoresCase(comparisonType));

    public static string Trim(string self)
    {
        int start = 0;
        int end = self.Length;
        while (start < end && Char.IsWhiteSpace(self[start]))
        {
            start++;
        }

        while (end > start && Char.IsWhiteSpace(self[end - 1]))
        {
            end--;
        }

        return self.Substring(start, end - start);
    }

    public static string Trim(string self, char trimChar) => TrimEnd(TrimStart(self, trimChar), trimChar);

    public static string TrimStart(string self)
    {
        int start = 0;
        while (start < self.Length && Char.IsWhiteSpace(self[start]))
        {
            start++;
        }

        return self.Substring(start);
    }

    public static string TrimStart(string self, char trimChar)
    {
        int start = 0;
        while (start < self.Length && self[start] == trimChar)
        {
            start++;
        }

        return self.Substring(start);
    }

    public static string TrimEnd(string self)
    {
        int end = self.Length;
        while (end > 0 && Char.IsWhiteSpace(self[end - 1]))
        {
            end--;
        }

        return self.Substring(0, end);
    }

    public static string TrimEnd(string self, char trimChar)
    {
        int end = self.Length;
        while (end > 0 && self[end - 1] == trimChar)
        {
            end--;
        }

        return self.Substring(0, end);
    }

    public static string[] Split(string self, char separator, StringSplitOptions options = StringSplitOptions.None) =>
        Pieces.Split(self, separator.ToString(), int.MaxValue, options);

    public static string[] Split(string self, char separator, int count, StringSplitOptions options = StringSplitOptions.None) =>
        Pieces.Split(self, separator.ToString(), count, options);

    public static string[] Split(string self, string? separator, StringSplitOptions options = StringSplitOptions.None) =>
        Pieces.Split(self, separator ?? "", int.MaxValue, options);

    public static string[] Split(string self, string? separator, int count, StringSplitOptions options = StringSplitOptions.None) =>
        Pieces.Split(self, separator ?? "", count, options);

    public static string Replace(string self, char oldChar, char newChar)
    {
        if (IndexOf(self, oldChar) < 0)
        {
            return self;
        }

        var characters = ToCharArray(self);
        for (int i = 0; i < characters.Length; i++)
        {
            if (characters[i] == oldChar)
            {
                characters[i] = newChar;
            }
        }

        return new string(characters);
    }

    public static string Replace(string self, string oldValue, string? newValue)
    {
        if (oldValue.Length == 0)
        {
            Failure.InvalidArgument();
        }

        int found = 0;
        for (int next = IndexOf(self, oldValue); next >= 0; next = IndexOf(self, oldValue, next + oldValue.Length))
        {
            found++;
        }

        if (found == 0)
        {
            return self;
        }

        string text = newValue ?? "";
        var characters = Pieces.NewCharacters(self.Length + (long)found * (text.Length - oldValue.Length));
        int position = 0;
        int read = 0;
        for (int i = 0; i < found; i++)
        {
            int next = IndexOf(self, oldValue, read);
            Pieces.Append(ref characters, ref position, self, read, next - read);
            Pieces.Append(ref characters, ref position, text, 0, text.Length);
            read = next + oldValue.Length;
        }

        Pieces.Append(ref characters, ref position, self, read, self.Length - read);
        return new string(characters);
    }

    public static string ToUpper(string self) => Casing.Convert(self, true);

    public static string ToUpperInvariant(string self) => Casing.Convert(self, true);

    public static string ToLower(string self) => Casing.Convert(self, false);

    public static string ToLowerInvariant(string self) => Casing.Convert(self, false);

    public static int CompareTo(string self, string? strB) => Compare(self, strB);

    public static int Compare(string? strA, string? strB)
    {
        if (strA == null)
        {
            return strB == null ? 0 : -1;
        }

        if (strB == null)
        {
            return 1;
        }

        int length = strA.Length < strB.Length ? strA.Length : strB.Length;
        for (int i = 0; i < length; i++)
        {
            if (strA[i] != strB[i])
            {
                return strA[i] - strB[i];
            }
        }

        return strA.Length - strB.Length;
    }

    public static int Compare(string? strA, string? strB, bool ignoreCase) => ignoreCase ? Casing.Compare(strA, strB) : Compare(strA, strB);

    public static int Compare(string? strA, string? strB, StringComparison comparisonType) =>
        IgnoresCase(comparisonType) ? Casing.Compare(strA, strB)
        : comparisonType == StringComparison.Ordinal ? CompareOrdinal(strA, strB)
        : Compare(strA, strB);

    /// <summary>.NET compares the first two characters before it looks at the lengths. Behind a short string it finds zeros.</summary>
    public static int CompareOrdinal(string? strA, string? strB)
    {
        if (strA == null || strB == null)
        {
            return Compare(strA, strB);
        }

        for (int i = 0; i < 2; i++)
        {
            int difference = (i < strA.Length ? strA[i] : 0) - (i < strB.Length ? strB[i] : 0);
            if (difference != 0)
            {
                return difference;
            }
        }

        return Compare(strA, strB);
    }

    /// <summary>Also for the method of an object.</summary>
    public static bool Equals(string? a, string? b, StringComparison comparisonType)
    {
        bool ignoresCase = IgnoresCase(comparisonType);
        return a == null || b == null ? a == b : a.Length == b.Length && HasAt(a, b, 0, ignoresCase);
    }

    public static string PadLeft(string self, int totalWidth) => PadLeft(self, totalWidth, ' ');

    public static string PadLeft(string self, int totalWidth, char paddingChar)
    {
        if (totalWidth < 0)
        {
            Failure.ArgumentOutOfRange();
        }

        return totalWidth <= self.Length ? self : new string(paddingChar, totalWidth - self.Length) + self;
    }

    public static string PadRight(string self, int totalWidth) => PadRight(self, totalWidth, ' ');

    public static string PadRight(string self, int totalWidth, char paddingChar)
    {
        if (totalWidth < 0)
        {
            Failure.ArgumentOutOfRange();
        }

        return totalWidth <= self.Length ? self : self + new string(paddingChar, totalWidth - self.Length);
    }

    public static string Remove(string self, int startIndex) => self.Substring(0, startIndex);

    public static string Remove(string self, int startIndex, int count)
    {
        CheckRange(self, startIndex, count);
        return self.Substring(0, startIndex) + self.Substring(startIndex + count);
    }

    public static string Insert(string self, int startIndex, string value) => self.Substring(0, startIndex) + value + self.Substring(startIndex);

    public static char[] ToCharArray(string self) => ToCharArray(self, 0, self.Length);

    public static char[] ToCharArray(string self, int startIndex, int length)
    {
        CheckRange(self, startIndex, length);
        var characters = new char[length];
        for (int i = 0; i < length; i++)
        {
            characters[i] = self[startIndex + i];
        }

        return characters;
    }

    private static void CheckRange(string text, int start, int count)
    {
        if (start < 0 || start > text.Length || count < 0 || count > text.Length - start)
        {
            Failure.ArgumentOutOfRange();
        }
    }

    /// <summary>All six kinds of comparison are one of two, because there is no culture.</summary>
    private static bool IgnoresCase(StringComparison comparison)
    {
        if (comparison < StringComparison.CurrentCulture || comparison > StringComparison.OrdinalIgnoreCase)
        {
            Failure.InvalidArgument();
        }

        return comparison == StringComparison.CurrentCultureIgnoreCase
            || comparison == StringComparison.InvariantCultureIgnoreCase
            || comparison == StringComparison.OrdinalIgnoreCase;
    }

    /// <summary>Whether another string is in this position, which can be outside of the text.</summary>
    private static bool HasAt(string text, string value, int position)
    {
        if (position < 0 || value.Length > text.Length - position)
        {
            return false;
        }

        for (int i = 0; i < value.Length; i++)
        {
            if (text[position + i] != value[i])
            {
                return false;
            }
        }

        return true;
    }

    private static bool HasAt(string text, string value, int position, bool ignoresCase) =>
        !ignoresCase ? HasAt(text, value, position)
        : position >= 0 && value.Length <= text.Length - position && Casing.AreEqual(text, position, value);

    /// <summary>Up to this length, comparing in each position is faster than what <see cref="TwoWay"/> has to do before it starts.</summary>
    private const int ShortLength = 8;

    private static int Find(string text, string value, int start, int count, bool ignoresCase)
    {
        if (value.Length > ShortLength)
        {
            return TwoWay.Find(text, start, count, value, ignoresCase, false);
        }

        for (int i = start; i <= start + count - value.Length; i++)
        {
            if (HasAt(text, value, i, ignoresCase))
            {
                return i;
            }
        }

        return -1;
    }

    /// <param name="start">Where the last character of a match can be. The length of the text means the same as the position before.</param>
    private static int FindLast(string text, string value, int start, bool ignoresCase)
    {
        if (text.Length == 0 && start == -1)
        {
            start = 0;
        }

        if (start < 0 || start > text.Length)
        {
            Failure.ArgumentOutOfRange();
        }

        int end = start == text.Length ? start : start + 1;
        if (value.Length > ShortLength)
        {
            return TwoWay.Find(text, 0, end, value, ignoresCase, true);
        }

        int index = end - value.Length;
        while (index >= 0 && !HasAt(text, value, index, ignoresCase))
        {
            index--;
        }

        return index < 0 ? -1 : index;
    }

    /// <summary>Another number each time the program runs, as in .NET.</summary>
    public static int GetHashCode(string self) => (int)TextHash.Of(self);
}
