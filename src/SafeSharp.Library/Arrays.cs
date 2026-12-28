using System;

namespace SafeSharp.Library;

/// <summary>
/// What the methods of System.Array do. A method with a parameter by value would take the array, so the compiler calls these instead and
/// lends it, see ADR-0043. The elements are values or strings.
/// </summary>
internal static class Arrays
{
    /// <summary>An array in which strings are empty, and not null as in .NET. Whoever calls it stores something in every element.</summary>
    public static T[] New<T>(int length) => new T[length];

    /// <summary>Merges ever longer sorted parts. Equal elements cannot be told apart, so their order makes no difference.</summary>
    public static void Sort<T>(ref T[] array)
    {
        int size = array.Length;
        var merged = new T[size];
        for (long length = 1; length < size; length *= 2)
        {
            for (long start = 0; start < size; start += 2 * length)
            {
                int middle = (int)Math.Min(start + length, size);
                int end = (int)Math.Min(start + 2 * length, size);
                int left = (int)start;
                int right = middle;
                for (int i = left; i < end; i++)
                {
                    bool takesRight = left == middle || (right < end && Values.IsLess(array[right], array[left]));
                    merged[i] = array[takesRight ? right : left];
                    if (takesRight)
                    {
                        right++;
                    }
                    else
                    {
                        left++;
                    }
                }
            }

            for (int i = 0; i < size; i++)
            {
                array[i] = merged[i];
            }
        }
    }

    public static void Reverse<T>(ref T[] array)
    {
        for (int i = 0, j = array.Length - 1; i < j; i++, j--)
        {
            T item = array[i];
            array[i] = array[j];
            array[j] = item;
        }
    }

    public static void Fill<T>(ref T[] array, T value)
    {
        for (int i = 0; i < array.Length; i++)
        {
            array[i] = value;
        }
    }

    public static void Clear<T>(ref T?[] array)
    {
        for (int i = 0; i < array.Length; i++)
        {
            array[i] = default;
        }
    }

    public static int IndexOf<T>(in T[] array, T value)
    {
        for (int i = 0; i < array.Length; i++)
        {
            if (Values.AreEqual(array[i], value))
            {
                return i;
            }
        }

        return -1;
    }

    public static int LastIndexOf<T>(in T[] array, T value)
    {
        int index = array.Length - 1;
        while (index >= 0 && !Values.AreEqual(array[index], value))
        {
            index--;
        }

        return index;
    }

    public static void Copy<T>(in T[] sourceArray, int sourceIndex, ref T[] destinationArray, int destinationIndex, int length)
    {
        CheckCopy(sourceArray.Length, sourceIndex, destinationArray.Length, destinationIndex, length);
        for (int i = 0; i < length; i++)
        {
            destinationArray[destinationIndex + i] = sourceArray[sourceIndex + i];
        }
    }

    public static void CopyStart<T>(in T[] sourceArray, ref T[] destinationArray, int length) => Copy(in sourceArray, 0, ref destinationArray, 0, length);

    public static void CopyStartWithin<T>(ref T[] array, int length) => CheckCopy(array.Length, 0, array.Length, 0, length);

    /// <summary>In one array, where both parts can overlap. The parameters are those of <see cref="Copy" /> without the first one.</summary>
    public static void CopyWithin<T>(int sourceIndex, ref T[] array, int destinationIndex, int length)
    {
        CheckCopy(array.Length, sourceIndex, array.Length, destinationIndex, length);
        if (sourceIndex < destinationIndex)
        {
            for (int i = length - 1; i >= 0; i--)
            {
                array[destinationIndex + i] = array[sourceIndex + i];
            }
        }
        else
        {
            for (int i = 0; i < length; i++)
            {
                array[destinationIndex + i] = array[sourceIndex + i];
            }
        }
    }

    private static void CheckCopy(int sourceLength, int sourceIndex, int destinationLength, int destinationIndex, int length)
    {
        if (length < 0 || sourceIndex < 0 || destinationIndex < 0)
        {
            Failure.ArgumentOutOfRange();
        }

        if (length > sourceLength - sourceIndex || length > destinationLength - destinationIndex)
        {
            Failure.InvalidArgument();
        }
    }
}
