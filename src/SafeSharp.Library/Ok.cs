namespace SafeSharp;

/// <summary>What a <see cref="Result{T, E}"/> has if an operation succeeded.</summary>
public readonly struct Ok<T>
{
    private readonly T? _value; // As in KeyValuePair.

    public Ok(T value)
    {
        _value = value;
    }

    public T Value => _value!;
}
