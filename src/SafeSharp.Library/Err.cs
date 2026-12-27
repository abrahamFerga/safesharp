namespace SafeSharp;

/// <summary>What a <see cref="Result{T, E}"/> has if an operation failed.</summary>
public readonly struct Err<E>
{
    private readonly E? _error; // As in KeyValuePair.

    public Err(E error)
    {
        _error = error;
    }

    public E Error => _error!;
}
