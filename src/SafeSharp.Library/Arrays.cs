using System;

namespace SafeSharp.Library;

/// <summary>
/// What the methods of System.Array do. A method with a parameter by value would take the array, so the compiler calls these instead and
/// lends it, see ADR-0043. The elements are values or strings, and for Sort also objects.
/// </summary>
internal static class Arrays
{
    /// <summary>An array in which strings are empty, and not null as in .NET. Whoever calls it stores something in every element.</summary>
    public static T[] New<T>(int length) => new T[length];

    /// <summary>In the order of .NET, see <see cref="Introsort"/>. Nothing is copied, so the elements can also be objects.</summary>
    public static void Sort<T>(ref T?[] array)
    {
        int count = array.Length;
        Introsort.Sort(ref array, count);
    }

    /// <summary>For strings that are never null. Sorting leaves places empty for a while, so it happens in another array.</summary>
    public static void SortPresent<T>(ref T[] array)
    {
        var items = new T?[array.Length];
        for (int i = 0; i < array.Length; i++)
        {
            items[i] = array[i];
        }

        Introsort.Sort(ref items, array.Length);
        for (int i = 0; i < array.Length; i++)
        {
            array[i] = items[i]!;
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
            if (Values.AreEqual(in array[i], in value))
            {
                return i;
            }
        }

        return -1;
    }

    public static int LastIndexOf<T>(in T[] array, T value)
    {
        int index = array.Length - 1;
        while (index >= 0 && !Values.AreEqual(in array[index], in value))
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
