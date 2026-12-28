namespace SafeSharp.Library;

/// <summary>
/// Reads floating-point numbers as .NET does with the invariant culture and its default styles, see ADR-0044. The result is always the
/// number nearest to the text, and the even one if two are equally near.
/// </summary>
internal static class FloatParser
{
    /// <summary>The digits that a <c>ulong</c> can hold, whatever they are.</summary>
    private const int MaxDigits = 19;

    /// <summary>The number in the middle between two doubles has at most 768 digits.</summary>
    private const int MaxExactDigits = 800;

    /// <summary>Enough for each of the two numbers that are compared, see ADR-0044.</summary>
    private const int ExactBits = 4_096;

    public static double Parse(string s)
    {
        if (!TryParse(s, out double result))
        {
            Failure.InvalidFormat();
        }

        return result;
    }

    public static float ParseSingle(string s)
    {
        if (!TryParseSingle(s, out float result))
        {
            Failure.InvalidFormat();
        }

        return result;
    }

    public static bool TryParse(string? s, out double result) => TryRead(s ?? "", 53, -1074, 971, out result);

    public static bool TryParseSingle(string? s, out float result)
    {
        bool isNumber = TryRead(s ?? "", 24, -149, 104, out double value);
        result = (float)value; // Exact.
        return isNumber;
    }

    /// <param name="bits">The size of a mantissa.</param>
    /// <param name="smallest">The exponent of the smallest numbers.</param>
    /// <param name="largest">The exponent of the largest numbers.</param>
    private static bool TryRead(string text, int bits, int smallest, int largest, out double result)
    {
        result = 0;
        int i = 0;
        while (i < text.Length && IsSpace(text[i]))
        {
            i++;
        }

        bool isNegative = i < text.Length && text[i] == '-';
        if (isNegative || (i < text.Length && text[i] == '+'))
        {
            i++;
        }

        ulong digits = 0;
        int count = 0; // Without zeros in front.
        long exponent = 0;
        int next = 0; // Of the first digit that is not in the number.
        bool isCut = false;
        bool hasDigits = false;
        bool hasPoint = false;
        for (; i < text.Length; i++)
        {
            char c = text[i];
            if (c >= '0' && c <= '9')
            {
                hasDigits = true;
                if (count < MaxDigits)
                {
                    digits = digits * 10 + (ulong)(c - '0');
                    count += digits == 0 ? 0 : 1;
                    exponent -= hasPoint ? 1 : 0;
                    continue;
                }

                next = next == 0 ? i : next;
                isCut = isCut || c != '0';
                exponent += hasPoint ? 0 : 1;
            }
            else if (c == '.' && !hasPoint)
            {
                hasPoint = true;
            }
            else if (c != ',' || !hasDigits || hasPoint)
            {
                break;
            }
        }

        if (!hasDigits)
        {
            return TryReadName(text, out result);
        }

        if (i < text.Length && (text[i] | 0x20) == 'e')
        {
            int first = i + 1;
            bool isSmall = first < text.Length && text[first] == '-';
            if (isSmall || (first < text.Length && text[first] == '+'))
            {
                first++;
            }

            if (first < text.Length && text[first] >= '0' && text[first] <= '9')
            {
                long given = 0;
                for (i = first; i < text.Length && text[i] >= '0' && text[i] <= '9'; i++)
                {
                    // No text is so long that it makes up for a larger exponent.
                    given = given < 1_000_000_000_000 ? given * 10 + (text[i] - '0') : given;
                }

                exponent += isSmall ? -given : given;
            }
        }

        while (i < text.Length && IsSpace(text[i]))
        {
            i++;
        }

        for (; i < text.Length; i++)
        {
            if (text[i] != '\0')
            {
                return false;
            }
        }

        double value = ToNumber(text, digits, exponent, isCut, next, bits, smallest, largest);
        result = isNegative ? -value : value;
        return true;
    }

    private static double ToNumber(string text, ulong digits, long exponent, bool isCut, int next, int bits, int smallest, int largest)
    {
        if (digits == 0 || exponent < PowerOfTen.Smallest)
        {
            return 0;
        }

        if (exponent > 308)
        {
            return double.PositiveInfinity;
        }

        int power = (int)exponent;
        int order = Round(digits, power, isCut, bits, smallest, out ulong mantissa, out int binary);
        if (order == Unknown)
        {
            order = CompareWithMiddle(text, digits, power, isCut, next, mantissa, binary);
        }

        if (order > 0 || (order == 0 && (mantissa & 1) != 0))
        {
            mantissa++;
        }

        if (binary > largest || (binary == largest && mantissa >> bits != 0))
        {
            return double.PositiveInfinity;
        }

        // Each product is exact, because the last one is.
        double value = mantissa;
        double factor = binary < 0 ? 0.5 : 2;
        for (int i = binary < 0 ? -binary : binary; i > 0; i >>= 1)
        {
            if ((i & 1) != 0)
            {
                value *= factor;
            }

            factor *= factor;
        }

        return value;
    }

    private const int Unknown = 2;

    /// <summary>
    /// Finds the mantissa of (digits * 10^power), rounded down, and its exponent. Returns whether the rest is less than half (-1),
    /// exactly half (0) or more (1), or <see cref="Unknown"/>. The idea to multiply with a power of ten of 128 bits, and to look at
    /// all digits only where that does not decide, is that of Daniel Lemire, "Number parsing at a gigabyte per second", 2021; the
    /// bounds are in ADR-0044.
    /// </summary>
    /// <param name="isCut">Whether more digits follow that are not all zero.</param>
    private static int Round(ulong digits, int power, bool isCut, int bits, int smallest, out ulong mantissa, out int exponent)
    {
        int zeros = 0;
        while (digits >> 63 == 0)
        {
            int step = digits >> 32 == 0 ? 32 : digits >> 48 == 0 ? 16 : digits >> 56 == 0 ? 8 : digits >> 60 == 0 ? 4 : 1;
            digits <<= step;
            zeros += step;
        }

        // The product has 189 or 190 bits. The number is not below it, and above it by less than 2 in the middle word, or by 4 more in
        // the upper word if there are more digits.
        PowerOfTen.Get(power, out ulong high, out ulong low);
        ulong carry = PowerOfTen.Multiply(low, digits, out ulong lowest);
        ulong upper = PowerOfTen.Multiply(high, digits, out ulong middle);
        middle += carry;
        if (middle < carry)
        {
            upper++;
        }

        // The mantissa is in the upper word, above this position.
        int position = (upper >> 61 == 0 ? 61 : 62) - bits;
        exponent = position + PowerOfTen.Log2(power) - 125 - zeros + 128;
        if (exponent < smallest)
        {
            position += smallest - exponent;
            exponent = smallest;
        }

        mantissa = 0;
        if (position > 63)
        {
            return -1;
        }

        mantissa = upper >> position;
        ulong rest = upper & ((1UL << position) - 1);
        ulong half = 1UL << (position - 1);
        bool isExact = !isCut && power >= 0 && power <= 54;
        if (rest > half || (rest == half && (middle != 0 || (isExact && lowest != 0))))
        {
            return 1;
        }

        if (isExact)
        {
            return rest == half ? 0 : -1;
        }

        ulong most = rest + (isCut ? 4UL : 0UL) + (middle >= 0xFFFF_FFFF_FFFF_FFFE ? 1UL : 0UL);
        return most < half ? -1 : Unknown;
    }

    /// <summary>Compares all digits with (mantissa + 1/2) * 2^exponent, exactly.</summary>
    /// <returns>See <see cref="Round"/>.</returns>
    private static int CompareWithMiddle(string text, ulong digits, int power, bool isCut, int next, ulong mantissa, int exponent)
    {
        var number = new BigNumber(digits, ExactBits);
        if (isCut)
        {
            int count = MaxDigits;
            for (int i = next; i < text.Length; i++)
            {
                char c = text[i];
                if (c == '.' || c == ',')
                {
                    continue;
                }

                if (c < '0' || c > '9')
                {
                    break;
                }

                if (count == MaxExactDigits)
                {
                    // All further digits only say whether the number is larger.
                    if (c == '0')
                    {
                        continue;
                    }

                    number.Multiply(10, 1);
                    power--;
                    break;
                }

                number.Multiply(10, (uint)(c - '0'));
                count++;
                power--;
            }
        }

        var middle = new BigNumber(2 * mantissa + 1, ExactBits);
        exponent--;
        if (power < 0)
        {
            middle.MultiplyByPowerOfFive(-power);
        }
        else
        {
            number.MultiplyByPowerOfFive(power);
        }

        // Both have the factor 2^power or 2^-power.
        int shift = exponent - power;
        if (shift < 0)
        {
            number.ShiftLeft(-shift);
        }
        else
        {
            middle.ShiftLeft(shift);
        }

        int order = BigNumber.Compare(in number, in middle);
        return order < 0 ? -1 : order > 0 ? 1 : 0;
    }

    /// <summary>The names of the numbers without digits. .NET allows more kinds of spaces around them than around a number.</summary>
    private static bool TryReadName(string text, out double result)
    {
        result = 0;
        int start = 0;
        int end = text.Length;
        while (start < end && IsAnySpace(text[start]))
        {
            start++;
        }

        while (end > start && IsAnySpace(text[end - 1]))
        {
            end--;
        }

        bool isNegative = start < end && text[start] == '-';
        if (isNegative || (start < end && text[start] == '+'))
        {
            start++;
        }

        if (IsName(text, start, end, "infinity"))
        {
            result = isNegative ? double.NegativeInfinity : double.PositiveInfinity;
            return true;
        }

        if (IsName(text, start, end, "nan"))
        {
            result = double.NaN;
            return true;
        }

        return false;
    }

    private static bool IsName(string text, int start, int end, string name)
    {
        if (end - start != name.Length)
        {
            return false;
        }

        for (int i = 0; i < name.Length; i++)
        {
            char c = text[start + i];
            if (c != name[i] && c != name[i] - 0x20)
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsSpace(char c) => c == ' ' || (c >= '\t' && c <= '\r');

    /// <summary>As <c>char.IsWhiteSpace</c>.</summary>
    private static bool IsAnySpace(char c) => IsSpace(c) || c == 0x85 || c == 0xA0 || c == 0x1680 || (c >= 0x2000 && c <= 0x200A)
        || c == 0x2028 || c == 0x2029 || c == 0x202F || c == 0x205F || c == 0x3000;
}
