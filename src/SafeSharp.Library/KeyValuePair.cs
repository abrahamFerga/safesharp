namespace System.Collections.Generic;

/// <summary>The fields can be null, because every struct has a value without a constructor. No program can make that one of a pair with strings, see ADR-0033.</summary>
public readonly struct KeyValuePair<TKey, TValue>
{
    private readonly TKey? _key;
    private readonly TValue? _value;

    public KeyValuePair(TKey key, TValue value)
    {
        _key = key;
        _value = value;
    }

    public TKey Key => _key!;

    public TValue Value => _value!;
}
