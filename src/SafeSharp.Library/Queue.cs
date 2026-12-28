using SafeSharp.Library;

namespace System.Collections.Generic;

public sealed class Queue<T>
{
    /// <summary>
    /// A circle: after the last element comes the first one. Elements that are objects are never null here, unless T
    /// includes null.
    /// </summary>
    private T?[] _items;
    private int _first;
    private int _size;

    public Queue()
    {
        _items = new T?[0];
    }

    public Queue(int capacity)
    {
        if (capacity < 0)
        {
            Failure.ArgumentOutOfRange();
        }

        _items = new T?[capacity];
    }

    public int Count => _size;

    public void Enqueue(T item)
    {
        if (_size == _items.Length)
        {
            var items = new T?[Growth.Next(_items.Length, _size + 1)];
            for (int i = 0; i < _size; i++)
            {
                items[i] = Slot.Take(ref _items[IndexOf(i)]);
            }

            _items = items;
            _first = 0;
        }

        _items[IndexOf(_size)] = item;
        _size++;
    }

    public T Dequeue()
    {
        if (_size == 0)
        {
            Failure.EmptyCollection();
        }

        T item = Slot.Take(ref _items[_first])!;
        _first = IndexOf(1);
        _size--;
        return item;
    }

    public T Peek()
    {
        if (_size == 0)
        {
            Failure.EmptyCollection();
        }

        return _items[_first]!;
    }

    public bool TryDequeue(out T? result)
    {
        if (_size == 0)
        {
            result = default;
            return false;
        }

        result = Dequeue();
        return true;
    }

    public bool TryPeek(out T? result)
    {
        if (_size == 0)
        {
            result = default;
            return false;
        }

        result = _items[_first];
        return true;
    }

    public void Clear()
    {
        if (Values.IsOwner<T>())
        {
            for (int i = 0; i < _size; i++)
            {
                _items[IndexOf(i)] = default;
            }
        }

        _first = 0;
        _size = 0;
    }

    public bool Contains(T item)
    {
        for (int i = 0; i < _size; i++)
        {
            if (Values.AreEqual(in _items[IndexOf(i)], in item))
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

    internal T ItemAt(int position) => _items[IndexOf(position)]!;

    private int IndexOf(int position)
    {
        int untilEnd = _items.Length - _first;
        return position < untilEnd ? _first + position : position - untilEnd;
    }
}
