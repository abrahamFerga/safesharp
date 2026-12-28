using SafeSharp.Library;

namespace System;

/// <summary>The members of <c>ulong</c>, see ADR-0043.</summary>
public static class UInt64
{
    public static ulong Parse(string s)
    {
        IntegerText.Fail(IntegerText.Read(s, ulong.MaxValue, 0, out ulong magnitude, out bool isNegative));
        return magnitude;
    }

    public static bool TryParse(string? s, out ulong result)
    {
        bool isValid = IntegerText.Read(s ?? "", ulong.MaxValue, 0, out ulong magnitude, out bool isNegative) == IntegerText.Valid;
        result = magnitude;
        return isValid;
    }

    public static int CompareTo(ulong self, ulong value) => self < value ? -1 : self > value ? 1 : 0;

    public static bool Equals(ulong self, ulong obj) => self == obj;

    public static int GetHashCode(ulong self) => (int)self ^ (int)(self >> 32);

    /// <summary>The compiler only allows the formats that this supports.</summary>
    public static string ToString(ulong self, string? format) =>
        IntegerText.Format(false, self, self, 64, format);
}
