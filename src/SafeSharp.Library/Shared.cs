namespace SafeSharp;

/// <summary>
/// ADR-0054. The compiler counts the shares: every copy of a <c>Shared&lt;T&gt;</c> is another one, and the object is freed with the last.
/// So nothing here may change the object, and the property only lends the content for reading.
/// </summary>
public sealed class Shared<T>
{
    private readonly T _value;

    public Shared(T value)
    {
        _value = value;
    }

    public T Value => _value;
}
