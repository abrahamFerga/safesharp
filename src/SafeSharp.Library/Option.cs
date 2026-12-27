using SafeSharp.Library;

namespace SafeSharp;

/// <summary>A value that can be absent, see ADR-0028. For an object, <c>C?</c> says the same.</summary>
public union Option<T>(Some<T>, None)
{
    public readonly bool IsSome => this is Some<T>;

    public readonly bool IsNone => this is None;

    /// <summary>The value. Without one, the program fails: ask <see cref="IsSome"/> first, or use a <c>switch</c>.</summary>
    public readonly T Unwrap()
    {
        if (this is Some<T> some)
        {
            return some.Value;
        }

        Failure.NoOptionValue();
        T? none = default;
        return none!;
    }
}
