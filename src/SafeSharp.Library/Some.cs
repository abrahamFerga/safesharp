namespace SafeSharp;

/// <summary>An <see cref="Option{T}"/> with a value.</summary>
public readonly struct Some<T>
    where T : unmanaged
{
    private readonly T _value;

    public Some(T value)
    {
        _value = value;
    }

    public T Value => _value;
}
