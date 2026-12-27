namespace SafeSharp.Library;

/// <summary>
/// What <c>Unwrap</c> and <c>UnwrapErr</c> do with a result or option that has an object: they take all of it. No instance method can
/// say so in C#, so the compiler calls these instead, see ADR-0030, section 9. They have no counterpart in .NET.
/// </summary>
internal static class Contents
{
    public static T UnwrapOfResult<T, E>(Result<T, E> result)
    {
        if (result is Ok<T> ok)
        {
            return ok.Value;
        }

        Failure.NoResultValue();
        T? none = default;
        return none!;
    }

    public static E UnwrapErrOfResult<T, E>(Result<T, E> result)
    {
        if (result is Err<E> err)
        {
            return err.Error;
        }

        Failure.NoResultError();
        E? none = default;
        return none!;
    }

    public static T UnwrapOfOption<T>(Option<T> option)
    {
        if (option is Some<T> some)
        {
            return some.Value;
        }

        Failure.NoOptionValue();
        T? none = default;
        return none!;
    }
}
