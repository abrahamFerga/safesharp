using SafeSharp.Library;

namespace System;

/// <summary>The members of <c>int</c>, see ADR-0043.</summary>
public static class Int32
{
    public static int Parse(string s)
    {
        IntegerText.Fail(IntegerText.Read(s, (ulong)int.MaxValue, (ulong)int.MaxValue + 1, out ulong magnitude, out bool isNegative));
        return (int)(isNegative ? 0 - magnitude : magnitude);
    }

    public static bool TryParse(string? s, out int result)
    {
        bool isValid = IntegerText.Read(s ?? "", (ulong)int.MaxValue, (ulong)int.MaxValue + 1, out ulong magnitude, out bool isNegative) == IntegerText.Valid;
        result = (int)(isNegative ? 0 - magnitude : magnitude);
        return isValid;
    }

    public static int CompareTo(int self, int value) => self < value ? -1 : self > value ? 1 : 0;

    public static bool Equals(int self, int obj) => self == obj;

    public static int GetHashCode(int self) => self;

    /// <summary>The compiler only allows the formats that this supports.</summary>
    public static string ToString(int self, string? format) =>
        IntegerText.Format(self < 0, self < 0 ? 0 - (ulong)self : (ulong)self, (ulong)self, 32, format);
}
