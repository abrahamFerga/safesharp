using SafeSharp.Library;

namespace System;

/// <summary>The members of <c>uint</c>, see ADR-0043.</summary>
public static class UInt32
{
    public static uint Parse(string s)
    {
        IntegerText.Fail(IntegerText.Read(s, uint.MaxValue, 0, out ulong magnitude, out bool isNegative));
        return (uint)magnitude;
    }

    public static bool TryParse(string? s, out uint result)
    {
        bool isValid = IntegerText.Read(s ?? "", uint.MaxValue, 0, out ulong magnitude, out bool isNegative) == IntegerText.Valid;
        result = (uint)magnitude;
        return isValid;
    }

    public static int CompareTo(uint self, uint value) => self < value ? -1 : self > value ? 1 : 0;

    public static bool Equals(uint self, uint obj) => self == obj;

    public static int GetHashCode(uint self) => (int)self;

    /// <summary>The compiler only allows the formats that this supports.</summary>
    public static string ToString(uint self, string? format) =>
        IntegerText.Format(false, self, self, 32, format);
}
