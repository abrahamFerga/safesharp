using SafeSharp.Library;

namespace System.Text;

/// <summary>
/// ADR-0027. .NET keeps the text in pieces; this keeps it in one array, which a program cannot tell, because it cannot ask for
/// the capacity.
/// </summary>
public sealed class StringBuilder
{
    private char[] _items;
    private int _size;

    public StringBuilder()
    {
        _items = new char[16];
    }

    public StringBuilder(int capacity)
    {
        if (capacity < 0)
        {
            Failure.ArgumentOutOfRange();
        }

        _items = new char[capacity];
    }

    public StringBuilder(string? value)
    {
        string text = value ?? "";
        _items = new char[text.Length];
        for (int i = 0; i < text.Length; i++)
        {
            _items[i] = text[i];
        }

        _size = text.Length;
    }

    public int Length
    {
        get => _size;
        set
        {
            if (value < 0)
            {
                Failure.ArgumentOutOfRange();
            }

            if (value > _size)
            {
                // Longer text can have been here before.
                Append('\0', value - _size);
            }

            _size = value;
        }
    }

    public char this[int index]
    {
        get
        {
            // The array can be longer than the text. Reading fails in another way than writing, as in .NET.
            return _items[index < _size ? index : -1];
        }
        set
        {
            if (index < 0 || index >= _size)
            {
                Failure.ArgumentOutOfRange();
            }

            _items[index] = value;
        }
    }

    public StringBuilder Append(string? value)
    {
        string text = value ?? "";
        Reserve(text.Length);
        for (int i = 0; i < text.Length; i++)
        {
            _items[_size + i] = text[i];
        }

        _size += text.Length;
        return this;
    }

    public StringBuilder Append(char value)
    {
        Reserve(1);
        _items[_size] = value;
        _size++;
        return this;
    }

    public StringBuilder Append(char value, int repeatCount)
    {
        if (repeatCount < 0)
        {
            Failure.ArgumentOutOfRange();
        }

        Reserve(repeatCount);
        for (int i = 0; i < repeatCount; i++)
        {
            _items[_size + i] = value;
        }

        _size += repeatCount;
        return this;
    }

    public StringBuilder Append(bool value)
    {
        Append(value ? "True" : "False");
        return this;
    }

    public StringBuilder Append(sbyte value)
    {
        AppendInteger(value);
        return this;
    }

    public StringBuilder Append(byte value)
    {
        AppendNatural(value);
        return this;
    }

    public StringBuilder Append(short value)
    {
        AppendInteger(value);
        return this;
    }

    public StringBuilder Append(ushort value)
    {
        AppendNatural(value);
        return this;
    }

    public StringBuilder Append(int value)
    {
        AppendInteger(value);
        return this;
    }

    public StringBuilder Append(uint value)
    {
        AppendNatural(value);
        return this;
    }

    public StringBuilder Append(long value)
    {
        AppendInteger(value);
        return this;
    }

    public StringBuilder Append(ulong value)
    {
        AppendNatural(value);
        return this;
    }

    public StringBuilder Append(float value)
    {
        if (!FloatText.IsFinite(value))
        {
            Append(FloatText.NameOf(value));
            return this;
        }

        Reserve(FloatText.MaxLength);
        _size += FloatText.WriteSingle(value, ref _items, _size);
        return this;
    }

    public StringBuilder Append(double value)
    {
        if (!FloatText.IsFinite(value))
        {
            Append(FloatText.NameOf(value));
            return this;
        }

        Reserve(FloatText.MaxLength);
        _size += FloatText.Write(value, ref _items, _size);
        return this;
    }

    public StringBuilder AppendLine()
    {
        Append(Environment.NewLine);
        return this;
    }

    public StringBuilder AppendLine(string? value)
    {
        Append(value);
        Append(Environment.NewLine);
        return this;
    }

    public StringBuilder Insert(int index, string? value)
    {
        if (index < 0 || index > _size)
        {
            Failure.ArgumentOutOfRange();
        }

        string text = value ?? "";
        MakeRoom(index, text.Length);
        for (int i = 0; i < text.Length; i++)
        {
            _items[index + i] = text[i];
        }

        return this;
    }

    public StringBuilder Insert(int index, char value)
    {
        if (index < 0 || index > _size)
        {
            Failure.ArgumentOutOfRange();
        }

        MakeRoom(index, 1);
        _items[index] = value;
        return this;
    }

    public StringBuilder Remove(int startIndex, int length)
    {
        if (length < 0 || startIndex < 0 || length > _size - startIndex)
        {
            Failure.ArgumentOutOfRange();
        }

        for (int i = startIndex + length; i < _size; i++)
        {
            _items[i - length] = _items[i];
        }

        _size -= length;
        return this;
    }

    public StringBuilder Clear()
    {
        _size = 0;
        return this;
    }

    public override string ToString() => new string(_items, 0, _size);

    public string ToString(int startIndex, int length)
    {
        if (startIndex < 0 || length < 0 || length > _size - startIndex)
        {
            Failure.ArgumentOutOfRange();
        }

        return new string(_items, startIndex, length);
    }

    private void AppendInteger(long value)
    {
        if (value < 0)
        {
            Append('-');
        }

        // The magnitude of the smallest number is no long.
        AppendNatural(value < 0 ? 0UL - (ulong)value : (ulong)value);
    }

    private void AppendNatural(ulong value)
    {
        int digits = 1;
        for (ulong rest = value / 10; rest > 0; rest /= 10)
        {
            digits++;
        }

        Reserve(digits);
        for (int i = digits - 1; i >= 0; i--)
        {
            _items[_size + i] = (char)('0' + (int)(value % 10));
            value /= 10;
        }

        _size += digits;
    }

    /// <summary>Moves the text from a position on, and makes it longer. The caller writes the characters between.</summary>
    private void MakeRoom(int index, int count)
    {
        Reserve(count);
        for (int i = _size - 1; i >= index; i--)
        {
            _items[i + count] = _items[i];
        }

        _size += count;
    }

    /// <summary>Makes room for more characters after the text.</summary>
    private void Reserve(int count)
    {
        if (count <= _items.Length - _size)
        {
            return;
        }

        if (count > int.MaxValue - _size)
        {
            Failure.ArgumentOutOfRange();
        }

        var items = new char[Growth.Next(_items.Length, _size + count)];
        for (int i = 0; i < _size; i++)
        {
            items[i] = _items[i];
        }

        _items = items;
    }
}
