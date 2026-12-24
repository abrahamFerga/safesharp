namespace SafeSharp;

/// <summary>
/// ADR-0038. The compiler only reads which methods the code calls. The runtime does that with the lock, so both methods can be called
/// through <c>in</c>.
/// </summary>
public sealed class Locked<T>
{
    private T _value;

    public Locked(T value)
    {
        _value = value;
    }

    public void Change<TChange>(ref TChange change)
        where TChange : IChange<T>
    {
        change.Change(ref _value);
    }

    public void WaitFor<TAttempt>(ref TAttempt attempt)
        where TAttempt : IAttempt<T>
    {
        if (attempt.CanChange(in _value))
        {
            attempt.Change(ref _value);
        }
    }
}
