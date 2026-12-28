using SafeSharp.Library;

namespace System;

/// <summary>The members of <c>short</c>, see ADR-0043.</summary>
public static class Int16
{
    public static short Parse(string s)
    {
        IntegerText.Fail(IntegerText.Read(s, (ulong)short.MaxValue, (ulong)short.MaxValue + 1, out ulong magnitude, out bool isNegative));
        return (short)(isNegative ? 0 - magnitude : magnitude);
    }

    public static bool TryParse(string? s, out short result)
    {
        bool isValid = IntegerText.Read(s ?? "", (ulong)short.MaxValue, (ulong)short.MaxValue + 1, out ulong magnitude, out bool isNegative) == IntegerText.Valid;
        result = (short)(isNegative ? 0 - magnitude : magnitude);
        return isValid;
    }

    public static int CompareTo(short self, short value) => self - value;

    public static bool Equals(short self, short obj) => self == obj;

    public static int GetHashCode(short self) => self;

    /// <summary>The compiler only allows the formats that this supports.</summary>
    public static string ToString(short self, string? format) =>
        IntegerText.Format(self < 0, self < 0 ? 0 - (ulong)self : (ulong)self, (ulong)self, 16, format);
}
