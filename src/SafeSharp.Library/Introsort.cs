namespace SafeSharp.Library;

/// <summary>
/// The sort of .NET (<c>GenericArraySortHelper&lt;T&gt;</c>, and <c>ArraySortHelper&lt;T&gt;</c> for nullable values), with the same comparisons in the same order. It is not stable, so equal
/// elements that can be told apart only end up where .NET puts them because every step is the same, see ADR-0052. Elements are moved
/// and never copied. A comparison that lies only gives a wrong order: every index stays inside of the part that is sorted.
/// </summary>
internal static class Introsort
{
    /// <summary>Up to this length, .NET inserts one element after the other.</summary>
    private const int Short = 16;

    /// <summary>Sorts the first elements of an array.</summary>
    public static void Sort<T>(ref T?[] items, int count)
    {
        // Double.CompareTo puts NaN first. .NET moves it there before it compares anything, because '<' gives no order with it.
        int start = 0;
        for (int i = 0; i < count; i++)
        {
            if (Values.IsNotANumber(in items[i]))
            {
                Swap(ref items, start, i);
                start++;
            }
        }

        int length = count - start;
        if (length > 1)
        {
            int depth = 2;
            for (int rest = length; rest > 1; rest /= 2)
            {
                depth += 2;
            }

            Sort(ref items, start, length, depth);
        }
    }

    private static void Sort<T>(ref T?[] items, int start, int length, int depth)
    {
        while (length > 1)
        {
            if (length == 2)
            {
                Order(ref items, start, start + 1);
                return;
            }

            if (length == 3)
            {
                Order(ref items, start, start + 1);
                Order(ref items, start, start + 2);
                Order(ref items, start + 1, start + 2);
                return;
            }

            if (length <= Short)
            {
                Insert(ref items, start, length);
                return;
            }

            if (depth == 0)
            {
                SortAsHeap(ref items, start, length);
                return;
            }

            depth--;
            int middle = Divide(ref items, start, length);
            Sort(ref items, middle + 1, start + length - middle - 1, depth);
            length = middle - start;
        }
    }

    /// <summary>Whether the first element comes before the second one. The first one is there; the second one can be null.</summary>
    private static bool IsLess<T>(ref T?[] items, int left, int right) => Values.Compare(in items[left], in items[right]) < 0;

    /// <summary>Swaps two elements if the first one comes after the second one.</summary>
    private static void Order<T>(ref T?[] items, int left, int right)
    {
        if (!Values.IsNull(in items[left]) && Values.Compare(in items[left], in items[right]) > 0)
        {
            Swap(ref items, left, right);
        }
    }

    /// <summary>Whether an element has no value that .NET could call. A nullable value goes to a comparer, which also takes null.</summary>
    private static bool IsAbsent<T>(in T? item) => !Values.IsNullableValue<T>() && Values.IsNull(in item);

    private static void Swap<T>(ref T?[] items, int left, int right)
    {
        T? item = Slot.Take(ref items[left]);
        items[left] = Slot.Take(ref items[right]);
        items[right] = item;
    }

    /// <summary>Puts what comes before the median of three elements in front of it, and the others behind it.</summary>
    /// <returns>The position of the median.</returns>
    private static int Divide<T>(ref T?[] items, int start, int length)
    {
        int last = start + length - 1;
        int middle = start + ((length - 1) >> 1);
        Order(ref items, start, middle);
        Order(ref items, start, last);
        Order(ref items, middle, last);

        // The median stays there until all others are in their part.
        int pivot = last - 1;
        Swap(ref items, middle, pivot);
        int left = start;
        int right = pivot;
        while (left < right)
        {
            if (Values.IsNullableValue<T>())
            {
                // The comparer gets the element first, and stops at equal ones, also at null.
                do
                {
                    left++;
                    if (left > last)
                    {
                        Failure.InvalidArgument(); // The comparison contradicts itself.
                    }
                }
                while (Values.Compare(in items[left], in items[pivot]) < 0);

                do
                {
                    right--;
                    if (right < start)
                    {
                        Failure.InvalidArgument();
                    }
                }
                while (Values.Compare(in items[pivot], in items[right]) < 0);

                if (left >= right)
                {
                    break;
                }

                Swap(ref items, left, right);
                continue;
            }

            bool isNull = Values.IsNull(in items[pivot]);
            while (left < pivot)
            {
                left++;
                if (isNull ? !Values.IsNull(in items[left]) : Values.Compare(in items[pivot], in items[left]) <= 0)
                {
                    break;
                }
            }

            while (right > start)
            {
                right--;
                if (isNull ? Values.IsNull(in items[right]) : Values.Compare(in items[pivot], in items[right]) >= 0)
                {
                    break;
                }
            }

            if (left >= right)
            {
                break;
            }

            Swap(ref items, left, right);
        }

        if (left != pivot)
        {
            Swap(ref items, left, pivot);
        }

        return left;
    }

    private static void SortAsHeap<T>(ref T?[] items, int start, int length)
    {
        for (int i = length >> 1; i >= 1; i--)
        {
            Sink(ref items, start, i, length);
        }

        for (int i = length; i > 1; i--)
        {
            Swap(ref items, start, start + i - 1);
            Sink(ref items, start, 1, i - 1);
        }
    }

    /// <summary>Moves an element down in a heap until both of its children come before it. Positions start with one.</summary>
    private static void Sink<T>(ref T?[] items, int start, int position, int length)
    {
        T? item = Slot.Take(ref items[start + position - 1]);
        while (position <= length >> 1)
        {
            int child = 2 * position;
            int index = start + child - 1;
            if (child < length && (IsAbsent(in items[index]) || IsLess(ref items, index, index + 1)))
            {
                child++;
                index++;
            }

            // Everywhere else, only the second one can be null. Here .NET calls the method of the first one and fails if there is
            // none, so an object of the program does the same. A string that is null comes first.
            if (Values.IsNull(in items[index]) || Values.Compare(in item, in items[index]) >= 0)
            {
                break;
            }

            items[start + position - 1] = Slot.Take(ref items[index]);
            position = child;
        }

        items[start + position - 1] = item;
    }

    private static void Insert<T>(ref T?[] items, int start, int length)
    {
        for (int i = start + 1; i < start + length; i++)
        {
            T? item = Slot.Take(ref items[i]);
            int hole = i;
            while (hole > start && (IsAbsent(in item) || Values.Compare(in item, in items[hole - 1]) < 0))
            {
                items[hole] = Slot.Take(ref items[hole - 1]);
                hole--;
            }

            items[hole] = item;
        }
    }
}
