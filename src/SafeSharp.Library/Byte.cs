using SafeSharp.Library;

namespace System;

/// <summary>The members of <c>byte</c>, see ADR-0043.</summary>
public static class Byte
{
    public static byte Parse(string s)
    {
        IntegerText.Fail(IntegerText.Read(s, byte.MaxValue, 0, out ulong magnitude, out bool isNegative));
        return (byte)magnitude;
    }

    public static bool TryParse(string? s, out byte result)
    {
        bool isValid = IntegerText.Read(s ?? "", byte.MaxValue, 0, out ulong magnitude, out bool isNegative) == IntegerText.Valid;
        result = (byte)magnitude;
        return isValid;
    }

    public static int CompareTo(byte self, byte value) => self - value;

    public static bool Equals(byte self, byte obj) => self == obj;

    public static int GetHashCode(byte self) => self;

    /// <summary>The compiler only allows the formats that this supports.</summary>
    public static string ToString(byte self, string? format) =>
        IntegerText.Format(false, self, self, 8, format);
}
