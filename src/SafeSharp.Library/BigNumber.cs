namespace SafeSharp.Library;

/// <summary>A natural number of any size, with only what the text of floating-point numbers needs, see ADR-0044.</summary>
internal sealed class BigNumber
{
    /// <summary>The lowest 32 bits come first. All after the last one that counts are zero.</summary>
    private uint[] _words;
    private int _count;

    /// <param name="value">What the number starts with.</param>
    /// <param name="bits">The size of the largest number that this one becomes.</param>
    public BigNumber(ulong value, int bits)
    {
        _words = new uint[bits / 32 + 3];
        _words[0] = (uint)value;
        _words[1] = (uint)(value >> 32);
        _count = _words[1] != 0 ? 2 : _words[0] != 0 ? 1 : 0;
    }

    public bool IsZero => _count == 0;

    public void Multiply(uint factor, uint added)
    {
        ulong carry = added;
        for (int i = 0; i < _count; i++)
        {
            carry += (ulong)_words[i] * factor;
            _words[i] = (uint)carry;
            carry >>= 32;
        }

        if (carry != 0)
        {
            _words[_count] = (uint)carry;
            _count++;
        }
    }

    public void MultiplyByPowerOfFive(int exponent)
    {
        for (; exponent >= 13; exponent -= 13)
        {
            Multiply(1_220_703_125, 0);
        }

        uint rest = 1;
        for (; exponent > 0; exponent--)
        {
            rest *= 5;
        }

        Multiply(rest, 0);
    }

    public void ShiftLeft(int bits)
    {
        int words = bits / 32;
        int rest = bits % 32;
        if (_count == 0)
        {
            return;
        }

        for (int i = _count + words; i >= 0; i--)
        {
            ulong both = i >= words && i < _count + words ? (ulong)_words[i - words] << 32 : 0;
            if (i > words)
            {
                both |= _words[i - words - 1];
            }

            _words[i] = (uint)(both << rest >> 32);
        }

        _count += words + 1;
        Trim();
    }

    /// <summary>Returns the remainder.</summary>
    public uint Divide(uint divisor)
    {
        ulong rest = 0;
        for (int i = _count - 1; i >= 0; i--)
        {
            rest = (rest << 32) | _words[i];
            _words[i] = (uint)(rest / divisor);
            rest %= divisor;
        }

        Trim();
        return (uint)rest;
    }

    /// <summary>Removes all bits from a position on and returns them. There are at most 32.</summary>
    public uint TakeFrom(int position)
    {
        int word = position / 32;
        int rest = position % 32;
        if (word >= _count)
        {
            return 0;
        }

        ulong both = (ulong)_words[word + 1] << 32 | _words[word];
        _words[word] = (uint)(both & ((1UL << rest) - 1));
        _words[word + 1] = 0;
        Trim();
        return (uint)(both >> rest);
    }

    /// <summary>Negative if the first number is smaller, positive if it is larger, and otherwise zero.</summary>
    public static int Compare(in BigNumber left, in BigNumber right)
    {
        if (left._count != right._count)
        {
            return left._count - right._count;
        }

        int i = left._count - 1;
        while (i >= 0 && left._words[i] == right._words[i])
        {
            i--;
        }

        return i < 0 ? 0 : left._words[i] < right._words[i] ? -1 : 1;
    }

    private void Trim()
    {
        while (_count > 0 && _words[_count - 1] == 0)
        {
            _count--;
        }
    }
}
