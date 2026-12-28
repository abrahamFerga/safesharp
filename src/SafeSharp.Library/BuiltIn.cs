namespace SafeSharp.Library;

/// <summary><c>CompareTo</c> and <c>GetHashCode</c> of numbers, characters, bools and strings, with the results of .NET.</summary>
internal static class BuiltIn
{
    public static int Compare(sbyte left, sbyte right) => left - right;

    public static int Compare(byte left, byte right) => left - right;

    public static int Compare(short left, short right) => left - right;

    public static int Compare(ushort left, ushort right) => left - right;

    public static int Compare(char left, char right) => left - right;

    public static int Compare(int left, int right) => left < right ? -1 : left > right ? 1 : 0;

    public static int Compare(uint left, uint right) => left < right ? -1 : left > right ? 1 : 0;

    public static int Compare(long left, long right) => left < right ? -1 : left > right ? 1 : 0;

    public static int Compare(ulong left, ulong right) => left < right ? -1 : left > right ? 1 : 0;

    public static int Compare(bool left, bool right) => left == right ? 0 : left ? 1 : -1;

    /// <summary>NaN is less than every number and equal to itself.</summary>
    public static int Compare(float left, float right) => left < right ? -1 : left > right ? 1 : left == right ? 0 : left == left ? 1 : right == right ? -1 : 0;

    /// <inheritdoc cref="Compare(float, float)"/>
    public static int Compare(double left, double right) => left < right ? -1 : left > right ? 1 : left == right ? 0 : left == left ? 1 : right == right ? -1 : 0;

    /// <summary>Without a culture: the difference of the first characters that differ, or else of the lengths.</summary>
    public static int Compare(string? left, string? right)
    {
        if (left == null)
        {
            return right == null ? 0 : -1;
        }

        if (right == null)
        {
            return 1;
        }

        int length = left.Length < right.Length ? left.Length : right.Length;
        for (int i = 0; i < length; i++)
        {
            if (left[i] != right[i])
            {
                return left[i] - right[i];
            }
        }

        return left.Length - right.Length;
    }

    public static int Hash(sbyte value) => value;

    public static int Hash(byte value) => value;

    public static int Hash(short value) => value;

    public static int Hash(ushort value) => value;

    public static int Hash(char value) => value | (value << 16);

    public static int Hash(int value) => value;

    public static int Hash(uint value) => (int)value;

    public static int Hash(long value) => (int)value ^ (int)(value >> 32);

    public static int Hash(ulong value) => (int)value ^ (int)(value >> 32);

    public static int Hash(bool value) => value ? 1 : 0;

    /// <summary>Another number each time the program runs, as in .NET.</summary>
    public static int Hash(string? value) => (int)TextHash.Of(value);
}
