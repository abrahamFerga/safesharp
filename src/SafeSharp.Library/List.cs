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

    /// <summary>The element that a foreach loop reads in this position.</summary>
    /// <summary>What the compiler calls for <c>(list[a], list[b]) = (list[b], list[a])</c>, see ADR-0048.</summary>
    internal void Swap(int first, int second)
    {
        if ((uint)first >= (uint)_size || (uint)second >= (uint)_size)
        {
            Failure.ArgumentOutOfRange();
        }

        Slot.Swap(ref _items, first, second);
    }

    internal T ItemAt(int position) => _items[position]!;

    private void Grow(int capacity)
    {
        Capacity = Growth.Next(_items.Length, capacity);
    }
}
