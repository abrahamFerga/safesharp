namespace SafeSharp.Library;

/// <summary>
/// The text of floating-point numbers, as .NET writes it with the invariant culture, see ADR-0044. Every operation on a
/// <c>double</c> here is a comparison, a conversion of an integer below 2^54 or a product with a power of two whose result is exact, so
/// nothing is rounded before the text is.
/// </summary>
internal static class FloatText
{
    /// <summary>The length of the longest text without a format, such as -1.2345678901234567E-308.</summary>
    public const int MaxLength = 24;

    private const uint Billion = 1_000_000_000;

    /// <summary>In 2^n, which is the smallest difference of two numbers.</summary>
    private const int SmallestDouble = -1074;
    private const int SmallestSingle = -149;

    public static string Of(double value)
    {
        if (!IsFinite(value))
        {
            return NameOf(value);
        }

        var text = new char[MaxLength];
        int length = Write(value, ref text, 0);
        return new string(text, 0, length);
    }

    public static string OfSingle(float value)
    {
        if (!IsFinite(value))
        {
            return NameOf(value);
        }

        var text = new char[MaxLength];
        int length = WriteSingle(value, ref text, 0);
        return new string(text, 0, length);
    }

    public static bool IsFinite(double value) => value - value == 0;

    /// <summary>The text of a number that is not finite.</summary>
    public static string NameOf(double value) => value != value ? "NaN" : value < 0 ? "-Infinity" : "Infinity";

    /// <summary>Writes the shortest text that gives a finite number back, and returns its length.</summary>
    public static int Write(double value, ref char[] text, int start)
    {
        Split(value, out ulong mantissa, out int exponent);
        return Write(IsNegative(value), mantissa, exponent, mantissa == 1UL << 52 && exponent > SmallestDouble, 17, ref text, start);
    }

    /// <inheritdoc cref="Write(double, ref char[], int)"/>
    public static int WriteSingle(float value, ref char[] text, int start)
    {
        // Exact. All bits that a float does not have are zero.
        Split(value, out ulong mantissa, out int exponent);
        int unused = exponent + 29 < SmallestSingle ? SmallestSingle - exponent : 29;
        if (mantissa != 0)
        {
            mantissa >>= unused;
            exponent += unused;
        }

        return Write(IsNegative(value), mantissa, exponent, mantissa == 1UL << 23 && exponent > SmallestSingle, 9, ref text, start);
    }

    /// <summary>
    /// The format F: the exact value, rounded to a number of digits after the point, and to the even digit if two are equally near.
    /// </summary>
    public static string Fixed(double value, int digits)
    {
        if (!IsFinite(value))
        {
            return NameOf(value);
        }

        Split(value, out ulong mantissa, out int exponent);
        int whole = exponent > 0 ? DigitsBefore(exponent) : 16;
        int end = whole + 2; // In front of the number, there is room for a sign and for one more digit.
        var text = new char[end + digits + 1];
        int start = exponent > 0 ? WriteLarge(mantissa, exponent, ref text, end) : WriteDigits(exponent > -64 ? mantissa >> -exponent : 0, ref text, end);
        if (digits > 0)
        {
            text[end] = '.';
            end++;
            for (int i = 0; i < digits; i++)
            {
                text[end + i] = '0';
            }
        }

        end += digits;
        int rest = exponent >= 0 ? -1
            : exponent >= -60 ? WriteFraction(mantissa & ((1UL << -exponent) - 1), -exponent, ref text, end - digits, end)
            : WriteSmall(mantissa, -exponent, ref text, end - digits, end);
        // The digits have even codes if they are even.
        if (rest > 0 || (rest == 0 && (text[end - 1] & 1) != 0))
        {
            start = Increment(ref text, start, end - 1);
        }

        if (IsNegative(value))
        {
            start--;
            text[start] = '-';
        }

        return new string(text, start, end - start);
    }

    /// <summary>The number is (mantissa * 2^exponent), and the mantissa has 53 bits, or fewer if the exponent is the smallest one.</summary>
    private static void Split(double value, out ulong mantissa, out int exponent)
    {
        double rest = value < 0 ? -value : value;
        exponent = 0;
        if (rest == 0)
        {
            mantissa = 0;
            return;
        }

        if (rest < 4.4501477170144028E-308) // 2^-1021, from which on the exponent is larger.
        {
            // Times 2^1074, which is no double.
            exponent = SmallestDouble;
            mantissa = (ulong)(rest * 4.49891379454319638E+161 * 4.49891379454319638E+161);
            return;
        }

        if (rest < 1.4916681462400413E-154) // 2^-511
        {
            rest *= 1.3407807929942597E+154; // 2^512
            exponent = -512;
        }

        // To at least 2^52 and less than 2^53.
        if (rest >= 9007199254740992)
        {
            for (int i = 512; i > 0; i >>= 1)
            {
                double factor = PowerOfTwo(i);
                if (rest * (1 / factor) >= 4503599627370496)
                {
                    rest *= 1 / factor;
                    exponent += i;
                }
            }
        }
        else
        {
            for (int i = 512; i > 0; i >>= 1)
            {
                double larger = rest * PowerOfTwo(i);
                if (larger < 9007199254740992)
                {
                    rest = larger;
                    exponent -= i;
                }
            }
        }

        mantissa = (ulong)rest;
    }

    private static double PowerOfTwo(int exponent) => exponent switch
    {
        1 => 2,
        2 => 4,
        4 => 16,
        8 => 256,
        16 => 65536,
        32 => 4294967296,
        64 => 18446744073709551616.0,
        128 => 3.4028236692093846E+38,
        256 => 1.157920892373162E+77,
        _ => 1.3407807929942597E+154,
    };

    private static bool IsNegative(double value) => value < 0 || (value == 0 && 1 / value < 0);

    private static int Write(bool isNegative, ulong mantissa, int exponent, bool isLowerNearer, int maxPoint, ref char[] text, int start)
    {
        int position = start;
        if (isNegative)
        {
            text[position] = '-';
            position++;
        }

        if (mantissa == 0)
        {
            text[position] = '0';
            return position + 1 - start;
        }

        ulong digits = FindShortest(mantissa, exponent, isLowerNearer, out int power);
        while (digits % 10 == 0)
        {
            digits /= 10;
            power++;
        }

        // The number is 0.123 * 10^point if the digits are 123.
        int count = CountDigits(digits);
        int point = count + power;
        if (point > maxPoint || point < -3)
        {
            int end = position + count;
            if (count > 1)
            {
                end++;
                WriteDigits(digits, ref text, end);
                text[position] = text[position + 1];
                text[position + 1] = '.';
            }
            else
            {
                WriteDigits(digits, ref text, end);
            }

            text[end] = 'E';
            text[end + 1] = point > 0 ? '+' : '-';
            int shown = point > 0 ? point - 1 : 1 - point;
            end += shown >= 100 ? 5 : 4;
            WriteDigits((ulong)shown, ref text, end);
            if (shown < 10)
            {
                text[end - 2] = '0';
            }

            return end - start;
        }

        if (point <= 0)
        {
            text[position] = '0';
            text[position + 1] = '.';
            position += 2;
            for (; point < 0; point++)
            {
                text[position] = '0';
                position++;
            }

            position += count;
            WriteDigits(digits, ref text, position);
            return position - start;
        }

        if (point >= count)
        {
            WriteDigits(digits, ref text, position + count);
            for (int i = count; i < point; i++)
            {
                text[position + i] = '0';
            }

            return position + point - start;
        }

        WriteDigits(digits, ref text, position + count + 1);
        for (int i = 0; i < point; i++)
        {
            text[position + i] = text[position + i + 1];
        }

        text[position + point] = '.';
        return position + count + 1 - start;
    }

    /// <summary>
    /// The shortest decimal number in the interval of all numbers that are rounded to this one, and the one nearest to it if there are
    /// several. The algorithm is Schubfach: Raffaele Giulietti, "The Schubfach way to render doubles", 2020, section 9. It says why
    /// 126 bits of the power of ten are enough to compare the numbers as if they were exact.
    /// </summary>
    /// <param name="isLowerNearer">Whether the next smaller number is only half as far away as the next larger one.</param>
    private static ulong FindShortest(ulong mantissa, int exponent, bool isLowerNearer, out int power)
    {
        // The largest power of ten that is not larger than the interval.
        power = (exponent * 1_262_611 - (isLowerNearer ? 524_031 : 0)) >> 22;
        int shift = exponent + PowerOfTen.Log2(-power) + 2;
        PowerOfTen.Get(-power, out ulong high, out ulong low);
        low++;
        if (low == 0)
        {
            high++;
        }

        // Four times the numbers, in units of this power of ten.
        ulong value = Scale(high, low, mantissa << 2 << shift);
        ulong smallest = Scale(high, low, ((mantissa << 2) - (isLowerNearer ? 1UL : 2UL)) << shift);
        ulong largest = Scale(high, low, ((mantissa << 2) + 2) << shift);

        // The ends of the interval belong to it if the mantissa is even, as when a text is read.
        ulong odd = mantissa & 1;
        ulong below = value >> 2;
        if (below >= 10)
        {
            ulong tens = below / 10 * 10;
            bool isLowerInside = smallest + odd <= tens << 2;
            bool isUpperInside = ((tens + 10) << 2) + odd <= largest;
            if (isLowerInside != isUpperInside)
            {
                return isLowerInside ? tens : tens + 10;
            }
        }

        bool isBelowInside = smallest + odd <= below << 2;
        bool isAboveInside = ((below + 1) << 2) + odd <= largest;
        if (isBelowInside != isAboveInside)
        {
            return isBelowInside ? below : below + 1;
        }

        ulong middle = (below << 2) + 2;
        return value < middle || (value == middle && (below & 1) == 0) ? below : below + 1;
    }

    /// <summary>
    /// The product divided by 2^127, rounded down; but its last bit is set if it is not exact. The factor is slightly too large, so a
    /// rest of less than 2^-63 is none.
    /// </summary>
    private static ulong Scale(ulong high, ulong low, ulong value)
    {
        ulong carry = PowerOfTen.Multiply(low, value, out _);
        ulong upper = PowerOfTen.Multiply(high, value, out ulong middle);
        middle += carry;
        if (middle < carry)
        {
            upper++;
        }

        return (upper << 1) | (middle >> 63) | (middle << 1 != 0 ? 1UL : 0UL);
    }

    private static int CountDigits(ulong value)
    {
        int count = 1;
        for (; value >= 10_000; value /= 10_000)
        {
            count += 4;
        }

        return value >= 1_000 ? count + 3 : value >= 100 ? count + 2 : value >= 10 ? count + 1 : count;
    }

    /// <summary>Writes a number up to a position, and returns where it starts.</summary>
    private static int WriteDigits(ulong value, ref char[] text, int end)
    {
        for (; value >= 10; value /= 10)
        {
            end--;
            text[end] = (char)('0' + (int)(value % 10));
        }

        end--;
        text[end] = (char)('0' + (int)value);
        return end;
    }

    /// <summary>The most digits that a number of more than 2^53 can have.</summary>
    private static int DigitsBefore(int exponent) => (((53 + exponent) * 1_262_611) >> 22) + 1;

    /// <summary>As <see cref="WriteDigits"/>, for a number with an exponent above zero.</summary>
    private static int WriteLarge(ulong mantissa, int exponent, ref char[] text, int end)
    {
        var rest = new BigNumber(mantissa, 53 + exponent);
        rest.ShiftLeft(exponent);
        while (true)
        {
            uint part = rest.Divide(Billion);
            if (rest.IsZero)
            {
                return WriteDigits(part, ref text, end);
            }

            WriteAll(part, 9, ref text, end);
            end -= 9;
        }
    }

    /// <summary>Writes digits with zeros in front of them.</summary>
    private static void WriteAll(uint value, int count, ref char[] text, int end)
    {
        for (int i = end - 1; i >= end - count; i--)
        {
            text[i] = (char)('0' + (int)(value % 10));
            value /= 10;
        }
    }

    /// <summary>
    /// Writes the digits of (fraction / 2^bits), which is less than one, as far as there is room. Returns whether what is left is more
    /// than half of the last digit (positive), exactly half (zero) or less (negative).
    /// </summary>
    private static int WriteFraction(ulong fraction, int bits, ref char[] text, int start, int end)
    {
        ulong mask = (1UL << bits) - 1;
        for (int i = start; i < end && fraction != 0; i++)
        {
            fraction *= 10;
            text[i] = (char)('0' + (int)(fraction >> bits));
            fraction &= mask;
        }

        ulong half = 1UL << (bits - 1);
        return fraction > half ? 1 : fraction == half ? 0 : -1;
    }

    /// <summary>As <see cref="WriteFraction"/>, for a mantissa and more bits than it has.</summary>
    private static int WriteSmall(ulong mantissa, int bits, ref char[] text, int start, int end)
    {
        var rest = new BigNumber(mantissa, bits + 32);
        for (int i = start; i < end && !rest.IsZero; i += 9)
        {
            int count = end - i < 9 ? end - i : 9;
            uint factor = 1;
            for (int j = 0; j < count; j++)
            {
                factor *= 10;
            }

            rest.Multiply(factor, 0);
            WriteAll(rest.TakeFrom(bits), count, ref text, i + count);
        }

        rest.ShiftLeft(1);
        return rest.TakeFrom(bits) == 0 ? -1 : rest.IsZero ? 0 : 1;
    }

    /// <summary>Adds one to the last digit. Returns where the number starts now.</summary>
    private static int Increment(ref char[] text, int start, int last)
    {
        int i = last;
        while (i >= start && (text[i] == '9' || text[i] == '.'))
        {
            if (text[i] == '9')
            {
                text[i] = '0';
            }

            i--;
        }

        if (i < start)
        {
            text[i] = '1';
            return i;
        }

        text[i] = (char)(text[i] + 1);
        return start;
    }
}
