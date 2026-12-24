namespace SafeSharp;

/// <summary>What a <see cref="Result{T, E}"/> has if an operation succeeded.</summary>
public readonly struct Ok<T>
    where T : unmanaged
{
    private readonly T _value;

    public Ok(T value)
    {
        _value = value;
    }

    public T Value => _value;
}
