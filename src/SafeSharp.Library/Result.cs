using SafeSharp.Library;

namespace SafeSharp;

/// <summary>The value of an operation, or why there is none, see ADR-0028.</summary>
public union Result<T, E>(Ok<T>, Err<E>)
{
    public readonly bool IsOk => this is Ok<T>;

    public readonly bool IsErr => this is Err<E>;

    /// <summary>The value. Without one, the program fails: ask <see cref="IsOk"/> first, or use a <c>switch</c>.</summary>
    public readonly T Unwrap()
    {
        if (this is Ok<T> ok)
        {
            return ok.Value;
        }

        Failure.NoResultValue();
        T? none = default;
        return none!;
    }

    /// <summary>The error. Without one, the program fails.</summary>
    public readonly E UnwrapErr()
    {
        if (this is Err<E> err)
        {
            return err.Error;
        }

        Failure.NoResultError();
        E? none = default;
        return none!;
    }
}
