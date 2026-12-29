namespace System;

/// <summary>
/// A tuple, see ADR-0048. The compiler reads, writes and makes it field by field. A field can be null, because every struct has a value
/// without a constructor; the type of the tuple says whether the program can see that.
/// </summary>
public struct ValueTuple<T1, T2>
{
    public T1? Item1;

    public T2? Item2;
}

/// <inheritdoc cref="ValueTuple{T1, T2}"/>
public struct ValueTuple<T1, T2, T3>
{
    public T1? Item1;

    public T2? Item2;

    public T3? Item3;
}

/// <inheritdoc cref="ValueTuple{T1, T2}"/>
public struct ValueTuple<T1, T2, T3, T4>
{
    public T1? Item1;

    public T2? Item2;

    public T3? Item3;

    public T4? Item4;
}

/// <inheritdoc cref="ValueTuple{T1, T2}"/>
public struct ValueTuple<T1, T2, T3, T4, T5>
{
    public T1? Item1;

    public T2? Item2;

    public T3? Item3;

    public T4? Item4;

    public T5? Item5;
}

/// <inheritdoc cref="ValueTuple{T1, T2}"/>
public struct ValueTuple<T1, T2, T3, T4, T5, T6>
{
    public T1? Item1;

    public T2? Item2;

    public T3? Item3;

    public T4? Item4;

    public T5? Item5;

    public T6? Item6;
}

/// <inheritdoc cref="ValueTuple{T1, T2}"/>
public struct ValueTuple<T1, T2, T3, T4, T5, T6, T7>
{
    public T1? Item1;

    public T2? Item2;

    public T3? Item3;

    public T4? Item4;

    public T5? Item5;

    public T6? Item6;

    public T7? Item7;
}
