using System;
using System.Text;

namespace SafeSharp.MiddleEnd;

// Lines with one number each. After the first line that is not one, every number is 0 and HasFailed stays true.
internal struct Input
{
    public bool HasFailed { get; private set; }

    public void Fail() => HasFailed = true;

    public void Expect(string line)
    {
        foreach (char c in line)
        {
            if (Console.Read() != c)
            {
                Fail();
                return;
            }
        }

        if (Console.Read() != '\n')
        {
            Fail();
        }
    }

    public long Read()
    {
        if (HasFailed)
        {
            return 0;
        }

        int next = Console.Read();
        bool isNegative = next == '-';
        if (isNegative)
        {
            next = Console.Read();
        }

        // Only the shortest way to write a number is valid: no 01 and no -0.
        bool startsWithZero = next == '0';
        int digits = 0;
        ulong value = 0;
        for (; next >= '0' && next <= '9'; next = Console.Read())
        {
            uint digit = (uint)(next - '0');
            digits++;
            if (digits > 19)
            {
                Fail();
                return 0;
            }

            value = value * 10 + digit;
        }

        ulong limit = isNegative ? 1UL << 63 : (1UL << 63) - 1;
        if (next != '\n' || digits == 0 || (startsWithZero && (digits > 1 || isNegative)) || value > limit)
        {
            Fail();
            return 0;
        }

        return isNegative ? -(long)value : (long)value;
    }

    public int ReadInt()
    {
        long value = Read();
        if (value != (int)value)
        {
            Fail();
            return 0;
        }

        return (int)value;
    }

    // A number from 0 to limit - 1.
    public int ReadBelow(int limit)
    {
        int value = ReadInt();
        if (value < 0 || value >= limit)
        {
            Fail();
            return 0;
        }

        return value;
    }

    public bool ReadBool() => ReadBelow(2) == 1;

    // Its length and its characters.
    public string ReadText()
    {
        var text = new StringBuilder();
        int length = ReadBelow(int.MaxValue);
        for (int i = 0; i < length && !HasFailed; i++)
        {
            text.Append((char)ReadBelow(65536));
        }

        return text.ToString();
    }

    public bool IsAtEnd() => !HasFailed && Console.Read() == -1;
}
