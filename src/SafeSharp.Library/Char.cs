using SafeSharp.Library;

namespace System;

/// <summary>The members of characters, see ADR-0043.</summary>
public static class Char
{
    public static bool IsAscii(char c) => c < 128;

    public static bool IsAsciiDigit(char c) => c >= '0' && c <= '9';

    public static bool IsAsciiLetter(char c) => IsAsciiLetterLower((char)(c | 0x20));

    public static bool IsAsciiLetterLower(char c) => c >= 'a' && c <= 'z';

    public static bool IsAsciiLetterUpper(char c) => c >= 'A' && c <= 'Z';

    public static bool IsAsciiLetterOrDigit(char c) => IsAsciiLetter(c) || IsAsciiDigit(c);

    public static bool IsAsciiHexDigit(char c) => IsAsciiHexDigitLower((char)(c | 0x20)) && c >= '0';

    public static bool IsAsciiHexDigitLower(char c) => IsAsciiDigit(c) || (c >= 'a' && c <= 'f');

    public static bool IsAsciiHexDigitUpper(char c) => IsAsciiDigit(c) || (c >= 'A' && c <= 'F');

    public static bool IsBetween(char c, char minInclusive, char maxInclusive) => (uint)(c - minInclusive) <= (uint)(maxInclusive - minInclusive);

    public static bool IsControl(char c) => (c & 0xFF7F) < 0x20 || c == 0x7F;

    public static bool IsDigit(char c) => c < 128 ? IsAsciiDigit(c) : Ranges.Has(CharTables.Digits, c);

    public static bool IsHighSurrogate(char c) => c >= 0xD800 && c <= 0xDBFF;

    public static bool IsLetter(char c) => c < 128 ? IsAsciiLetter(c) : Ranges.Has(CharTables.Letters, c);

    public static bool IsLetterOrDigit(char c) => c < 128 ? IsAsciiLetterOrDigit(c) : IsLetter(c) || IsDigit(c);

    public static bool IsLower(char c) => c < 128 ? IsAsciiLetterLower(c) : Ranges.Has(CharTables.Lower, c);

    public static bool IsLowSurrogate(char c) => c >= 0xDC00 && c <= 0xDFFF;

    public static bool IsNumber(char c) => c < 128 ? IsAsciiDigit(c) : Ranges.Has(CharTables.Numbers, c);

    public static bool IsPunctuation(char c) => Ranges.Has(CharTables.Punctuation, c);

    public static bool IsSurrogate(char c) => c >= 0xD800 && c <= 0xDFFF;

    public static bool IsSymbol(char c) => Ranges.Has(CharTables.Symbols, c);

    public static bool IsUpper(char c) => c < 128 ? IsAsciiLetterUpper(c) : Ranges.Has(CharTables.Upper, c);

    public static bool IsWhiteSpace(char c) => c < 0x1680
        ? c == ' ' || (c >= '\t' && c <= '\r') || c == 0x85 || c == 0xA0
        : c == 0x1680 || (c >= 0x2000 && c <= 0x200A) || c == 0x2028 || c == 0x2029 || c == 0x202F || c == 0x205F || c == 0x3000;

    public static char ToLower(char c) => Casing.Of(c, false);

    public static char ToLowerInvariant(char c) => Casing.Of(c, false);

    public static char ToUpper(char c) => Casing.Of(c, true);

    public static char ToUpperInvariant(char c) => Casing.Of(c, true);

    public static int CompareTo(char self, char value) => self - value;

    public static bool Equals(char self, char obj) => self == obj;

    public static int GetHashCode(char self) => self | (self << 16);
}
