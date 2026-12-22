using SafeSharp.Library;

namespace System;

/// <summary>Only functions whose results are exactly specified, so that they are the same everywhere.</summary>
public static class Math
{
    /// <summary>From here on, every double is an integer.</summary>
    private const double FirstWithoutFraction = 4503599627370496;

    public static sbyte Abs(sbyte value)
    {
        if (value < 0)
        {
            value = (sbyte)-value;
            if (value < 0)
            {
                Failure.ArithmeticOverflow();
            }
        }

        return value;
    }

    public static short Abs(short value)
    {
        if (value < 0)
        {
            value = (short)-value;
            if (value < 0)
            {
                Failure.ArithmeticOverflow();
            }
        }

        return value;
    }

    public static int Abs(int value)
    {
        if (value < 0)
        {
            value = -value;
            if (value < 0)
            {
                Failure.ArithmeticOverflow();
            }
        }

        return value;
    }

    public static long Abs(long value)
    {
        if (value < 0)
        {
            value = -value;
            if (value < 0)
            {
                Failure.ArithmeticOverflow();
            }
        }

        return value;
    }

    /// <summary>Also removes the sign of zero.</summary>
    public static float Abs(float value) => value < 0 ? -value : value + 0;

    public static double Abs(double value) => value < 0 ? -value : value + 0;

    public static sbyte Min(sbyte val1, sbyte val2) => val1 <= val2 ? val1 : val2;

    public static byte Min(byte val1, byte val2) => val1 <= val2 ? val1 : val2;

    public static short Min(short val1, short val2) => val1 <= val2 ? val1 : val2;

    public static ushort Min(ushort val1, ushort val2) => val1 <= val2 ? val1 : val2;

    public static int Min(int val1, int val2) => val1 <= val2 ? val1 : val2;

    public static uint Min(uint val1, uint val2) => val1 <= val2 ? val1 : val2;

    public static long Min(long val1, long val2) => val1 <= val2 ? val1 : val2;

    public static ulong Min(ulong val1, ulong val2) => val1 <= val2 ? val1 : val2;

    /// <summary>NaN if one of the values is NaN. Negative zero is less than zero.</summary>
    public static float Min(float val1, float val2)
    {
        if (val1 == val2)
        {
            return 1f / val1 < 1f / val2 ? val1 : val2;
        }

        return val1 < val2 || val1 != val1 ? val1 : val2;
    }

    public static double Min(double val1, double val2)
    {
        if (val1 == val2)
        {
            return 1.0 / val1 < 1.0 / val2 ? val1 : val2;
        }

        return val1 < val2 || val1 != val1 ? val1 : val2;
    }

    public static sbyte Max(sbyte val1, sbyte val2) => val1 >= val2 ? val1 : val2;

    public static byte Max(byte val1, byte val2) => val1 >= val2 ? val1 : val2;

    public static short Max(short val1, short val2) => val1 >= val2 ? val1 : val2;

    public static ushort Max(ushort val1, ushort val2) => val1 >= val2 ? val1 : val2;

    public static int Max(int val1, int val2) => val1 >= val2 ? val1 : val2;

    public static uint Max(uint val1, uint val2) => val1 >= val2 ? val1 : val2;

    public static long Max(long val1, long val2) => val1 >= val2 ? val1 : val2;

    public static ulong Max(ulong val1, ulong val2) => val1 >= val2 ? val1 : val2;

    /// <summary>NaN if one of the values is NaN. Negative zero is less than zero.</summary>
    public static float Max(float val1, float val2)
    {
        if (val1 == val2)
        {
            return 1f / val1 > 1f / val2 ? val1 : val2;
        }

        return val1 > val2 || val1 != val1 ? val1 : val2;
    }

    public static double Max(double val1, double val2)
    {
        if (val1 == val2)
        {
            return 1.0 / val1 > 1.0 / val2 ? val1 : val2;
        }

        return val1 > val2 || val1 != val1 ? val1 : val2;
    }

    public static sbyte Clamp(sbyte value, sbyte min, sbyte max)
    {
        if (min > max)
        {
            Failure.InvalidArgument();
        }

        return value < min ? min : value > max ? max : value;
    }

    public static byte Clamp(byte value, byte min, byte max)
    {
        if (min > max)
        {
            Failure.InvalidArgument();
        }

        return value < min ? min : value > max ? max : value;
    }

    public static short Clamp(short value, short min, short max)
    {
        if (min > max)
        {
            Failure.InvalidArgument();
        }

        return value < min ? min : value > max ? max : value;
    }

    public static ushort Clamp(ushort value, ushort min, ushort max)
    {
        if (min > max)
        {
            Failure.InvalidArgument();
        }

        return value < min ? min : value > max ? max : value;
    }

    public static int Clamp(int value, int min, int max)
    {
        if (min > max)
        {
            Failure.InvalidArgument();
        }

        return value < min ? min : value > max ? max : value;
    }

    public static uint Clamp(uint value, uint min, uint max)
    {
        if (min > max)
        {
            Failure.InvalidArgument();
        }

        return value < min ? min : value > max ? max : value;
    }

    public static long Clamp(long value, long min, long max)
    {
        if (min > max)
        {
            Failure.InvalidArgument();
        }

        return value < min ? min : value > max ? max : value;
    }

    public static ulong Clamp(ulong value, ulong min, ulong max)
    {
        if (min > max)
        {
            Failure.InvalidArgument();
        }

        return value < min ? min : value > max ? max : value;
    }

    public static float Clamp(float value, float min, float max)
    {
        if (min > max)
        {
            Failure.InvalidArgument();
        }

        return value < min ? min : value > max ? max : value;
    }

    public static double Clamp(double value, double min, double max)
    {
        if (min > max)
        {
            Failure.InvalidArgument();
        }

        return value < min ? min : value > max ? max : value;
    }

    public static int Sign(sbyte value) => value < 0 ? -1 : value > 0 ? 1 : 0;

    public static int Sign(short value) => value < 0 ? -1 : value > 0 ? 1 : 0;

    public static int Sign(int value) => value < 0 ? -1 : value > 0 ? 1 : 0;

    public static int Sign(long value) => value < 0 ? -1 : value > 0 ? 1 : 0;

    public static int Sign(float value)
    {
        if (value != value)
        {
            Failure.NotANumber();
        }

        return value < 0 ? -1 : value > 0 ? 1 : 0;
    }

    public static int Sign(double value)
    {
        if (value != value)
        {
            Failure.NotANumber();
        }

        return value < 0 ? -1 : value > 0 ? 1 : 0;
    }

    public static double Truncate(double d)
    {
        if (!(d > -FirstWithoutFraction && d < FirstWithoutFraction))
        {
            return d; // Also infinity and NaN.
        }

        double whole = (long)d;
        return whole == 0 ? d * 0 : whole; // Keeps the sign of zero.
    }

    public static double Floor(double d)
    {
        double whole = Truncate(d);
        return whole > d ? whole - 1 : whole;
    }

    public static double Ceiling(double a)
    {
        double whole = Truncate(a);
        return whole < a ? whole + 1 : whole;
    }

    /// <summary>To the nearest integer, and to the even one if there are two.</summary>
    public static double Round(double a)
    {
        double whole = Truncate(a);
        double rest = a - whole; // Exact, with the sign of the argument.
        bool isOdd = ((long)whole & 1) != 0;
        if (rest > 0.5 || (rest == 0.5 && isOdd))
        {
            return whole + 1;
        }

        return rest < -0.5 || (rest == -0.5 && isOdd) ? whole - 1 : whole;
    }
}
