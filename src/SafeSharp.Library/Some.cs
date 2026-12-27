namespace SafeSharp;

/// <summary>An <see cref="Option{T}"/> with a value.</summary>
public readonly struct Some<T>
{
    private readonly T? _value; // As in KeyValuePair.

    public Some(T value)
    {
        _value = value;
    }

    public T Value => _value!;
}
