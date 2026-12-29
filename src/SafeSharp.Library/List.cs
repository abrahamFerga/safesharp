using SafeSharp.Library;

namespace System.Collections.Generic;

/// <summary>Elements and capacity are the same as in .NET after every operation.</summary>
public sealed class List<T>
{
    /// <summary>Elements that are objects are never null here, unless T includes null.</summary>
    private T?[] _items;
    private int _size;

    public List()
    {
        _items = new T?[0];
    }

    public List(int capacity)
    {
        if (capacity < 0)
        {
            Failure.ArgumentOutOfRange();
        }

        _items = new T?[capacity];
    }

    public int Count => _size;

    public int Capacity
    {
        get => _items.Length;
        set
        {
            if (value < _size)
            {
                Failure.ArgumentOutOfRange();
            }

            if (value != _items.Length)
            {
                var items = new T?[value];
                for (int i = 0; i < _size; i++)
                {
                    items[i] = Slot.Take(ref _items[i]);
                }

                _items = items;
            }
        }
    }

    public T this[int index]
    {
        get
        {
            if ((uint)index >= (uint)_size)
            {
                Failure.ArgumentOutOfRange();
            }

            return _items[index]!;
        }
        set
        {
            if ((uint)index >= (uint)_size)
            {
                Failure.ArgumentOutOfRange();
            }

            _items[index] = value;
        }
    }

    public void Add(T item)
    {
        if (_size == _items.Length)
        {
            Grow(_size + 1);
        }

        _items[_size] = item;
        _size++;
    }

    public void Insert(int index, T item)
    {
        if ((uint)index > (uint)_size)
        {
            Failure.ArgumentOutOfRange();
        }

        if (_size == _items.Length)
        {
            Grow(_size + 1);
        }

        for (int i = _size; i > index; i--)
        {
            _items[i] = Slot.Take(ref _items[i - 1]);
        }

        _items[index] = item;
        _size++;
    }

    public void RemoveAt(int index)
    {
        if ((uint)index >= (uint)_size)
        {
            Failure.ArgumentOutOfRange();
        }

        if (Values.IsOwner<T>())
        {
            _items[index] = default;
        }

        _size--;
        for (int i = index; i < _size; i++)
        {
            _items[i] = Slot.Take(ref _items[i + 1]);
        }
    }

    public void RemoveRange(int index, int count)
    {
        if (index < 0 || count < 0)
        {
            Failure.ArgumentOutOfRange();
        }

        if (_size - index < count)
        {
            Failure.InvalidArgument();
        }

        if (Values.IsOwner<T>())
        {
            for (int i = 0; i < count; i++)
            {
                _items[index + i] = default;
            }
        }

        _size -= count;
        for (int i = index; i < _size; i++)
        {
            _items[i] = Slot.Take(ref _items[i + count]);
        }
    }

    public void Clear()
    {
        if (Values.IsOwner<T>())
        {
            for (int i = 0; i < _size; i++)
            {
                _items[i] = default;
            }
        }

        _size = 0;
    }

    public void Reverse()
    {
        for (int i = 0, j = _size - 1; i < j; i++, j--)
        {
            T? item = Slot.Take(ref _items[i]);
            _items[i] = Slot.Take(ref _items[j]);
            _items[j] = item;
        }
    }

    public bool Contains(T item) => IndexOf(item) >= 0;

    public int IndexOf(T item)
    {
        for (int i = 0; i < _size; i++)
        {
            if (Values.AreEqual(in _items[i], in item))
            {
                return i;
            }
        }

        return -1;
    }

    public int LastIndexOf(T item)
    {
        int index = _size - 1;
        while (index >= 0 && !Values.AreEqual(in _items[index], in item))
        {
            index--;
        }

        return index;
    }

    public bool Remove(T item)
    {
        int index = IndexOf(item);
        if (index < 0)
        {
            return false;
        }

        RemoveAt(index);
        return true;
    }

    /// <summary>Equal elements end up in the order of .NET, see <see cref="Introsort"/>.</summary>
    public void Sort()
    {
        Introsort.Sort(ref _items, _size);
    }

    /// <summary>The position of an element that is equal to the item in a sorted list, or the complement of where it belongs.</summary>
    public int BinarySearch(T item)
    {
        int low = 0;
        int high = _size - 1;
        while (low <= high)
        {
            int middle = low + ((high - low) >> 1);
            int order = Values.IsNull(in _items[middle]) ? (Values.IsNull(in item) ? 0 : -1) : Values.Compare(in _items[middle], in item);
            if (order == 0)
            {
                return middle;
            }

            if (order < 0)
            {
                low = middle + 1;
            }
            else
            {
                high = middle - 1;
            }
        }

        return ~low;
    }

    /// <summary>
    /// The same steps as .NET, because it leaves equal elements in an order that a program can see. Elements only change places, so a
    /// comparison that contradicts itself loses none. See ADR-0049.
    /// </summary>
    public void Sort(Comparison<T> comparison)
    {
        if (_size > 1)
        {
            int depth = 1;
            for (int n = _size; n > 1; n >>= 1)
            {
                depth++;
            }

            SortPart(0, _size, 2 * depth, comparison);
        }
    }

    /// <param name="depth">How many times it may still divide the part before it uses a heap.</param>
    private void SortPart(int start, int count, int depth, Comparison<T> comparison)
    {
        while (count > 1)
        {
            if (count <= 16)
            {
                if (count == 2)
                {
                    SwapIfGreater(start, start + 1, comparison);
                }
                else if (count == 3)
                {
                    SwapIfGreater(start, start + 1, comparison);
                    SwapIfGreater(start, start + 2, comparison);
                    SwapIfGreater(start + 1, start + 2, comparison);
                }
                else
                {
                    InsertEach(start, count, comparison);
                }

                return;
            }

            if (depth == 0)
            {
                SortAsHeap(start, count, comparison);
                return;
            }

            depth--;
            int middle = Divide(start, count, comparison);
            SortPart(start + middle + 1, count - (middle + 1), depth, comparison);
            count = middle;
        }
    }

    /// <summary>Puts smaller elements before a chosen one and larger ones behind it, and returns where that is now.</summary>
    private int Divide(int start, int count, Comparison<T> comparison)
    {
        int last = count - 1;
        int middle = last >> 1;
        SwapIfGreater(start, start + middle, comparison);
        SwapIfGreater(start, start + last, comparison);
        SwapIfGreater(start + middle, start + last, comparison);

        // The chosen element waits in the last place but one.
        int chosen = start + last - 1;
        SwapItems(start + middle, chosen);
        int left = 0;
        int right = last - 1;
        while (left < right)
        {
            do
            {
                left++;
                if (left == count)
                {
                    Failure.InvalidArgument(); // The comparison contradicts itself.
                }
            }
            while (comparison(_items[start + left]!, _items[chosen]!) < 0);

            do
            {
                right--;
                if (right < 0)
                {
                    Failure.InvalidArgument();
                }
            }
            while (comparison(_items[chosen]!, _items[start + right]!) < 0);

            if (left >= right)
            {
                break;
            }

            SwapItems(start + left, start + right);
        }

        if (left != last - 1)
        {
            SwapItems(start + left, chosen);
        }

        return left;
    }

    private void InsertEach(int start, int count, Comparison<T> comparison)
    {
        for (int i = start + 1; i < start + count; i++)
        {
            T? item = Slot.Take(ref _items[i]);
            int j = i - 1;
            while (j >= start && comparison(item!, _items[j]!) < 0)
            {
                _items[j + 1] = Slot.Take(ref _items[j]);
                j--;
            }

            _items[j + 1] = item;
        }
    }

    private void SortAsHeap(int start, int count, Comparison<T> comparison)
    {
        for (int i = count >> 1; i >= 1; i--)
        {
            SinkInHeap(start, i, count, comparison);
        }

        for (int i = count; i > 1; i--)
        {
            SwapItems(start, start + i - 1);
            SinkInHeap(start, 1, i - 1, comparison);
        }
    }

    /// <param name="node">Counted from one.</param>
    private void SinkInHeap(int start, int node, int count, Comparison<T> comparison)
    {
        T? item = Slot.Take(ref _items[start + node - 1]);
        while (node <= count >> 1)
        {
            int child = 2 * node;
            if (child < count && comparison(_items[start + child - 1]!, _items[start + child]!) < 0)
            {
                child++;
            }

            if (comparison(item!, _items[start + child - 1]!) >= 0)
            {
                break;
            }

            _items[start + node - 1] = Slot.Take(ref _items[start + child - 1]);
            node = child;
        }

        _items[start + node - 1] = item;
    }

    private void SwapIfGreater(int i, int j, Comparison<T> comparison)
    {
        if (comparison(_items[i]!, _items[j]!) > 0)
        {
            SwapItems(i, j);
        }
    }

    private void SwapItems(int i, int j)
    {
        T? item = Slot.Take(ref _items[i]);
        _items[i] = Slot.Take(ref _items[j]);
        _items[j] = item;
    }

    public void ForEach(Action<T> action)
    {
        for (int i = 0; i < _size; i++)
        {
            action(_items[i]!);
        }
    }

    public bool Exists(Predicate<T> match) => FindIndex(match) >= 0;

    public bool TrueForAll(Predicate<T> match)
    {
        for (int i = 0; i < _size; i++)
        {
            if (!match(_items[i]!))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Lends an object, as the indexer does.</summary>
    public T? Find(Predicate<T> match)
    {
        for (int i = 0; i < _size; i++)
        {
            if (match(_items[i]!))
            {
                return _items[i];
            }
        }

        return default;
    }

    public int FindIndex(Predicate<T> match)
    {
        for (int i = 0; i < _size; i++)
        {
            if (match(_items[i]!))
            {
                return i;
            }
        }

        return -1;
    }

    public int FindLastIndex(Predicate<T> match)
    {
        int index = _size - 1;
        while (index >= 0 && !match(_items[index]!))
        {
            index--;
        }

        return index;
    }

    public int RemoveAll(Predicate<T> match)
    {
        int kept = 0;
        for (int i = 0; i < _size; i++)
        {
            if (!match(_items[i]!))
            {
                if (kept != i)
                {
                    _items[kept] = Slot.Take(ref _items[i]);
                }

                kept++;
            }
        }

        if (Values.IsOwner<T>())
        {
            for (int i = kept; i < _size; i++)
            {
                _items[i] = default;
            }
        }

        int removed = _size - kept;
        _size = kept;
        return removed;
    }

    public T[] ToArray()
    {
        var items = new T[_size];
        for (int i = 0; i < _size; i++)
        {
            items[i] = _items[i]!;
        }

        return items;
    }

    public int EnsureCapacity(int capacity)
    {
        if (capacity < 0)
        {
            Failure.ArgumentOutOfRange();
        }

        if (_items.Length < capacity)
        {
            Grow(capacity);
        }

        return _items.Length;
    }

    public void TrimExcess()
    {
        int threshold = (int)(_items.Length * 0.9);
        if (_size < threshold)
        {
            Capacity = _size;
        }
    }

    /// <summary>What the compiler calls for <c>(list[a], list[b]) = (list[b], list[a])</c>, see ADR-0048.</summary>
    internal void Swap(int first, int second)
    {
        if ((uint)first >= (uint)_size || (uint)second >= (uint)_size)
        {
            Failure.ArgumentOutOfRange();
        }

        Slot.Swap(ref _items, first, second);
    }

    /// <summary>The element that a foreach loop reads in this position.</summary>
    internal T ItemAt(int position) => _items[position]!;

    private void Grow(int capacity)
    {
        Capacity = Growth.Next(_items.Length, capacity);
    }
}
