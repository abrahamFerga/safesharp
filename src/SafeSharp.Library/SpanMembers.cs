using System;

namespace SafeSharp.Library;

/// <summary>
/// The members of spans and of <c>MemoryExtensions</c> that the compiler does not implement itself, see ADR-0050. The elements are
/// values or strings, which C# has no constraint for.
/// </summary>
internal static class SpanMembers
{
    public static void CopyTo<T>(ReadOnlySpan<T> source, Span<T> destination)
        where T : unmanaged
    {
        if (!TryCopyTo(source, destination))
        {
            Failure.InvalidArgument();
        }
    }

    public static bool TryCopyTo<T>(ReadOnlySpan<T> source, Span<T> destination)
        where T : unmanaged
    {
        if (source.Length > destination.Length)
        {
            return false;
        }

        for (int i = 0; i < source.Length; i++)
        {
            destination[i] = source[i];
        }

        return true;
    }

    public static void Fill<T>(Span<T> span, T value)
        where T : unmanaged
    {
        for (int i = 0; i < span.Length; i++)
        {
            span[i] = value;
        }
    }

    public static void Clear<T>(Span<T> span)
        where T : unmanaged
    {
        for (int i = 0; i < span.Length; i++)
        {
            span[i] = default;
        }
    }

    public static T[] ToArray<T>(ReadOnlySpan<T> span)
        where T : unmanaged
    {
        T[] array = new T[span.Length];
        for (int i = 0; i < array.Length; i++)
        {
            array[i] = span[i];
        }

        return array;
    }

    public static bool SequenceEqual<T>(ReadOnlySpan<T> span, ReadOnlySpan<T> other)
        where T : unmanaged
    {
        if (span.Length != other.Length)
        {
            return false;
        }

        for (int i = 0; i < span.Length; i++)
        {
            if (!Values.AreEqual(in span[i], in other[i]))
            {
                return false;
            }
        }

        return true;
    }

    public static int IndexOf<T>(ReadOnlySpan<T> span, T value)
        where T : unmanaged
    {
        for (int i = 0; i < span.Length; i++)
        {
            // Here .NET calls Equals of the value and not of the element, unlike in its collections.
            if (Values.AreEqual(in value, in span[i]))
            {
                return i;
            }
        }

        return -1;
    }

    public static bool Contains<T>(ReadOnlySpan<T> span, T value)
        where T : unmanaged => IndexOf(span, value) >= 0;
}
