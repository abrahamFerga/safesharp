using SafeSharp.Library;

namespace System;

/// <summary>The members of <c>sbyte</c>, see ADR-0043.</summary>
public static class SByte
{
    public static sbyte Parse(string s)
    {
        IntegerText.Fail(IntegerText.Read(s, (ulong)sbyte.MaxValue, (ulong)sbyte.MaxValue + 1, out ulong magnitude, out bool isNegative));
        return (sbyte)(isNegative ? 0 - magnitude : magnitude);
    }

    public static bool TryParse(string? s, out sbyte result)
    {
        bool isValid = IntegerText.Read(s ?? "", (ulong)sbyte.MaxValue, (ulong)sbyte.MaxValue + 1, out ulong magnitude, out bool isNegative) == IntegerText.Valid;
        result = (sbyte)(isNegative ? 0 - magnitude : magnitude);
        return isValid;
    }

    public static int CompareTo(sbyte self, sbyte value) => self - value;

    public static bool Equals(sbyte self, sbyte obj) => self == obj;

    public static int GetHashCode(sbyte self) => self;

    /// <summary>The compiler only allows the formats that this supports.</summary>
    public static string ToString(sbyte self, string? format) =>
        IntegerText.Format(self < 0, self < 0 ? 0 - (ulong)self : (ulong)self, (ulong)self, 8, format);
}
