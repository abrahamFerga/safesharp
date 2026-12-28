using SafeSharp.Library;

namespace System.Collections.Generic;

public sealed class Stack<T>
{
    /// <summary>Elements that are objects are never null here, unless T includes null.</summary>
    private T?[] _items;
    private int _size;

    public Stack()
    {
        _items = new T?[0];
    }

    public Stack(int capacity)
    {
        if (capacity < 0)
        {
            Failure.ArgumentOutOfRange();
        }

        _items = new T?[capacity];
    }

    public int Count => _size;

    public void Push(T item)
    {
        if (_size == _items.Length)
        {
            var items = new T?[Growth.Next(_items.Length, _size + 1)];
            for (int i = 0; i < _size; i++)
            {
                items[i] = Slot.Take(ref _items[i]);
            }

            _items = items;
        }

        _items[_size] = item;
        _size++;
    }

    public T Pop()
    {
        if (_size == 0)
        {
            Failure.EmptyCollection();
        }

        _size--;
        return Slot.Take(ref _items[_size])!;
    }

    public T Peek()
    {
        if (_size == 0)
        {
            Failure.EmptyCollection();
        }

        return _items[_size - 1]!;
    }

    public bool TryPop(out T? result)
    {
        if (_size == 0)
        {
            result = default;
            return false;
        }

        _size--;
        result = Slot.Take(ref _items[_size]);
        return true;
    }

    public bool TryPeek(out T? result)
    {
        if (_size == 0)
        {
            result = default;
            return false;
        }

        result = _items[_size - 1];
        return true;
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

    /// <summary>The last item comes first.</summary>
    public bool Contains(T item)
    {
        for (int i = 0; i < _size; i++)
        {
            if (Values.AreEqual(in _items[_size - 1 - i], in item))
            {
                return true;
            }
        }

        return false;
    }

    public T[] ToArray()
    {
        var items = new T[_size];
        for (int i = 0; i < _size; i++)
        {
            items[i] = ItemAt(i);
        }

        return items;
    }

    internal T ItemAt(int position) => _items[_size - 1 - position]!;
}
