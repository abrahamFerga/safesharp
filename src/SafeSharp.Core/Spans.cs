using System;

namespace SafeSharp;

/// <summary>What .NET lacks for spans.</summary>
public static class Spans
{
    /// <summary>
    /// The elements before a position and those from it on. The compiler knows that these two do not overlap, so both can be changed
    /// at the same time.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The position is negative or after the end.</exception>
    public static void Split<T>(Span<T> span, int position, out Span<T> first, out Span<T> second)
    {
        first = span[..position];
        second = span[position..];
    }
}
