using SafeSharp.Library;

namespace System;

/// <summary>The members of <c>long</c>, see ADR-0043.</summary>
public static class Int64
{
    public static long Parse(string s)
    {
        IntegerText.Fail(IntegerText.Read(s, (ulong)long.MaxValue, (ulong)long.MaxValue + 1, out ulong magnitude, out bool isNegative));
        return (long)(isNegative ? 0 - magnitude : magnitude);
    }

    public static bool TryParse(string? s, out long result)
    {
        bool isValid = IntegerText.Read(s ?? "", (ulong)long.MaxValue, (ulong)long.MaxValue + 1, out ulong magnitude, out bool isNegative) == IntegerText.Valid;
        result = (long)(isNegative ? 0 - magnitude : magnitude);
        return isValid;
    }

    public static int CompareTo(long self, long value) => self < value ? -1 : self > value ? 1 : 0;

    public static bool Equals(long self, long obj) => self == obj;

    public static int GetHashCode(long self) => (int)self ^ (int)(self >> 32);

    /// <summary>The compiler only allows the formats that this supports.</summary>
    public static string ToString(long self, string? format) =>
        IntegerText.Format(self < 0, self < 0 ? 0 - (ulong)self : (ulong)self, (ulong)self, 64, format);
}
