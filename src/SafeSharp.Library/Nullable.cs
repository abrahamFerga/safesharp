using SafeSharp.Library;

namespace System;

/// <summary>A value that can be missing, see ADR-0048. Without one, both fields are zero, so that equal ones have equal fields.</summary>
public struct Nullable<T>
{
    private readonly bool _hasValue;
    private readonly T? _value;

    public Nullable(T value)
    {
        _hasValue = true;
        _value = value;
    }

    public readonly bool HasValue => _hasValue;

    public readonly T Value
    {
        get
        {
            if (!_hasValue)
            {
                Failure.NoOptionValue();
            }

            return _value!;
        }
    }

    public readonly T GetValueOrDefault() => _value!;

    public readonly T GetValueOrDefault(T defaultValue) => _hasValue ? _value! : defaultValue;
}
