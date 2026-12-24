using System;

namespace SafeSharp;

// A stand-in for the types that WP-15 adds to SafeSharp.Core: the listing of ADR-0028, section 2, with the failures of
// its section 5 written as exceptions. The flagship uses nothing that is not in that listing. WP-15 replaces this project.
public readonly struct Ok<T> where T : unmanaged { public Ok(T value) { Value = value; } public T Value { get; } }
public readonly struct Err<E> where E : unmanaged { public Err(E error) { Error = error; } public E Error { get; } }

public union Result<T, E>(Ok<T>, Err<E>)
    where T : unmanaged
    where E : unmanaged
{
    public bool IsOk => this is Ok<T>;
    public bool IsErr => this is Err<E>;

    public T Unwrap() => this is Ok<T> ok ? ok.Value : throw new InvalidOperationException("result has no value");
    public E UnwrapErr() => this is Err<E> err ? err.Error : throw new InvalidOperationException("result has no error");
}

public readonly struct Some<T> where T : unmanaged { public Some(T value) { Value = value; } public T Value { get; } }
public readonly struct None { }

public union Option<T>(Some<T>, None)
    where T : unmanaged
{
    public bool IsSome => this is Some<T>;
    public bool IsNone => this is None;

    public T Unwrap() => this is Some<T> some ? some.Value : throw new InvalidOperationException("option has no value");
}
