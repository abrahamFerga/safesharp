using SafeSharp.Library;

namespace System;

/// <summary>The members of <c>ushort</c>, see ADR-0043.</summary>
public static class UInt16
{
    public static ushort Parse(string s)
    {
        IntegerText.Fail(IntegerText.Read(s, ushort.MaxValue, 0, out ulong magnitude, out bool isNegative));
        return (ushort)magnitude;
    }

    public static bool TryParse(string? s, out ushort result)
    {
        bool isValid = IntegerText.Read(s ?? "", ushort.MaxValue, 0, out ulong magnitude, out bool isNegative) == IntegerText.Valid;
        result = (ushort)magnitude;
        return isValid;
    }

    public static int CompareTo(ushort self, ushort value) => self - value;

    public static bool Equals(ushort self, ushort obj) => self == obj;

    public static int GetHashCode(ushort self) => self;

    /// <summary>The compiler only allows the formats that this supports.</summary>
    public static string ToString(ushort self, string? format) =>
        IntegerText.Format(false, self, self, 16, format);
}
