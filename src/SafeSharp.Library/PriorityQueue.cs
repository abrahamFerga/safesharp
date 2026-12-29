using SafeSharp.Library;

namespace System.Collections.Generic;

/// <summary>
/// The heap of .NET, in which each node has up to four children. Every step is the same, so elements with equal priorities leave it in the
/// same order. See ADR-0052.
/// </summary>
public sealed class PriorityQueue<TElement, TPriority>
{
    private const int Children = 4;

    /// <summary>In used positions never null, unless the type of the elements includes null.</summary>
    private TElement?[] _elements;
    private TPriority?[] _priorities;
    private int _size;

    public PriorityQueue()
    {
        _elements = new TElement?[0];
        _priorities = new TPriority?[0];
    }

    public PriorityQueue(int initialCapacity)
    {
        if (initialCapacity < 0)
        {
            Failure.ArgumentOutOfRange();
        }

        _elements = new TElement?[initialCapacity];
        _priorities = new TPriority?[initialCapacity];
    }

    public int Count => _size;

    public void Enqueue(TElement element, TPriority priority)
    {
        if (_size == _elements.Length)
        {
            Grow(_size + 1);
        }

        int position = _size;
        _size++;
        while (position > 0)
        {
            int parent = (position - 1) / Children;
            if (Values.Compare(in priority, in _priorities[parent]) >= 0)
            {
                break;
            }

            Move(parent, position);
            position = parent;
        }

        _elements[position] = element;
        _priorities[position] = priority;
    }

    public TElement Dequeue()
    {
        if (_size == 0)
        {
            Failure.EmptyCollection();
        }

        TElement? element = Slot.Take(ref _elements[0]);
        TPriority? priority = Slot.Take(ref _priorities[0]);
        RemoveRoot();
        return element!;
    }

    public TElement Peek()
    {
        if (_size == 0)
        {
            Failure.EmptyCollection();
        }

        return _elements[0]!;
    }

    public bool TryDequeue(out TElement? element, out TPriority? priority)
    {
        if (_size == 0)
        {
            element = default;
            priority = default;
            return false;
        }

        element = Slot.Take(ref _elements[0]);
        priority = Slot.Take(ref _priorities[0]);
        RemoveRoot();
        return true;
    }

    public bool TryPeek(out TElement? element, out TPriority? priority)
    {
        if (_size == 0)
        {
            element = default;
            priority = default;
            return false;
        }

        element = _elements[0];
        priority = _priorities[0];
        return true;
    }

    /// <summary>The same as adding an element and then taking one, but faster.</summary>
    public TElement EnqueueDequeue(TElement element, TPriority priority)
    {
        if (_size == 0 || Values.Compare(in priority, in _priorities[0]) <= 0)
        {
            return element;
        }

        TElement? first = Slot.Take(ref _elements[0]);
        Sink(element, priority);
        return first!;
    }

    /// <summary>The same as taking an element and then adding one, but faster.</summary>
    public TElement DequeueEnqueue(TElement element, TPriority priority)
    {
        if (_size == 0)
        {
            Failure.EmptyCollection();
        }

        TElement? first = Slot.Take(ref _elements[0]);
        if (Values.Compare(in priority, in _priorities[0]) > 0)
        {
            Sink(element, priority);
        }
        else
        {
            _elements[0] = element;
            _priorities[0] = priority;
        }

        return first!;
    }

    public void Clear()
    {
        for (int i = 0; i < _size; i++)
        {
            if (Values.IsOwner<TElement>())
            {
                _elements[i] = default;
            }

            if (Values.IsOwner<TPriority>())
            {
                _priorities[i] = default;
            }
        }

        _size = 0;
    }

    public int EnsureCapacity(int capacity)
    {
        if (capacity < 0)
        {
            Failure.ArgumentOutOfRange();
        }

        if (_elements.Length < capacity)
        {
            Grow(capacity);
        }

        return _elements.Length;
    }

    /// <summary>Fills the empty root with the last element.</summary>
    private void RemoveRoot()
    {
        _size--;
        if (_size > 0)
        {
            TElement? element = Slot.Take(ref _elements[_size]);
            TPriority? priority = Slot.Take(ref _priorities[_size]);
            Sink(element!, priority!);
        }
    }

    /// <summary>Puts an element where the root was, or below it.</summary>
    private void Sink(TElement element, TPriority priority)
    {
        int position = 0;
        while (position <= (_size - 2) / Children && _size > 1)
        {
            int first = position * Children + 1;
            int smallest = first;
            for (int i = first + 1; i < _size && i < first + Children; i++)
            {
                if (Values.Compare(in _priorities[i], in _priorities[smallest]) < 0)
                {
                    smallest = i;
                }
            }

            if (Values.Compare(in priority, in _priorities[smallest]) <= 0)
            {
                break;
            }

            Move(smallest, position);
            position = smallest;
        }

        _elements[position] = element;
        _priorities[position] = priority;
    }

    private void Move(int from, int to)
    {
        _elements[to] = Slot.Take(ref _elements[from]);
        _priorities[to] = Slot.Take(ref _priorities[from]);
    }

    private void Grow(int needed)
    {
        int capacity = Growth.Next(_elements.Length, needed);
        if (capacity < _elements.Length + 4)
        {
            capacity = _elements.Length + 4;
        }

        var elements = new TElement?[capacity];
        var priorities = new TPriority?[capacity];
        for (int i = 0; i < _size; i++)
        {
            elements[i] = Slot.Take(ref _elements[i]);
            priorities[i] = Slot.Take(ref _priorities[i]);
        }

        _elements = elements;
        _priorities = priorities;
    }
}
