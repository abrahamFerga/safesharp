namespace SafeSharp.Library;

/// <summary>Integers of all types from text and as text, see ADR-0043.</summary>
internal static class IntegerText
{
    public const int Valid = 0;
    private const int Malformed = 1;
    private const int TooLarge = 2;

    /// <summary>
    /// Reads a number as NumberStyles.Integer of .NET allows it: white space around it, a sign in front of the digits, and zero
    /// characters after everything.
    /// </summary>
    /// <param name="largest">The largest number.</param>
    /// <param name="smallest">The smallest number without its sign.</param>
    /// <param name="magnitude">The number without its sign, or zero if it is not valid.</param>
    public static int Read(string text, ulong largest, ulong smallest, out ulong magnitude, out bool isNegative)
    {
        magnitude = 0;
        isNegative = false;
        int i = 0;
        while (i < text.Length && IsSpace(text[i]))
        {
            i++;
        }

        if (i < text.Length && (text[i] == '-' || text[i] == '+'))
        {
            isNegative = text[i] == '-';
            i++;
        }

        ulong limit = isNegative ? smallest : largest;
        ulong number = 0;
        bool isTooLarge = false;
        int first = i;
        while (i < text.Length && text[i] >= '0' && text[i] <= '9')
        {
            ulong digit = (ulong)(text[i] - '0');
            if (digit > limit || number > (limit - digit) / 10)
            {
                isTooLarge = true;
            }

            number = isTooLarge ? 0 : number * 10 + digit;
            i++;
        }

        if (i == first)
        {
            return Malformed;
        }

        while (i < text.Length && IsSpace(text[i]))
        {
            i++;
        }

        while (i < text.Length)
        {
            if (text[i] != '\0')
            {
                return Malformed;
            }

            i++;
        }

        if (isTooLarge)
        {
            return TooLarge;
        }

        magnitude = number;
        return Valid;
    }

    /// <summary>Ends the program if a number was not valid.</summary>
    public static void Fail(int result)
    {
        if (result == Malformed)
        {
            Failure.InvalidFormat();
        }

        if (result == TooLarge)
        {
            Failure.ArithmeticOverflow();
        }
    }

    private static bool IsSpace(char value) => value == ' ' || (value >= '\t' && value <= '\r');

    /// <param name="bits">The number in two's complement, with more bits than its type has.</param>
    /// <param name="size">The number of bits of its type.</param>
    /// <param name="format">None, or a letter that the compiler has checked, with up to nine digits.</param>
    public static string Format(bool isNegative, ulong magnitude, ulong bits, int size, string? format)
    {
        string text = format ?? "";
        char kind = text.Length == 0 ? 'G' : text[0];
        int width = 1;
        if (text.Length > 1)
        {
            width = 0;
            for (int i = 1; i < text.Length; i++)
            {
                width = width * 10 + (text[i] - '0');
            }
        }

        if (kind == 'X' || kind == 'x')
        {
            return Digits(size == 64 ? bits : bits & ((1UL << size) - 1), 16, width, false, kind == 'X' ? 'A' : 'a');
        }

        return kind == 'B' || kind == 'b' ? Digits(size == 64 ? bits : bits & ((1UL << size) - 1), 2, width, false, 'A')
            : Digits(magnitude, 10, width, isNegative, 'A');
    }

    private static string Digits(ulong value, uint radix, int width, bool isNegative, char ten)
    {
        int count = 1;
        for (ulong rest = value / radix; rest > 0; rest /= radix)
        {
            count++;
        }

        count = count < width ? width : count;
        var characters = Pieces.NewCharacters((long)count + (isNegative ? 1 : 0));
        for (int i = characters.Length - 1; i >= 0; i--)
        {
            uint digit = (uint)(value % radix);
            characters[i] = (char)(digit < 10 ? '0' + digit : ten + digit - 10);
            value /= radix;
        }

        if (isNegative)
        {
            characters[0] = '-';
        }

        return new string(characters);
    }
}
