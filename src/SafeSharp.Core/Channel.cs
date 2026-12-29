using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Threading;

namespace SafeSharp;

/// <summary>
/// Hands objects and values from some threads to others, in the order in which they come. Every thread can send and receive. Share it as
/// a <see cref="Shared{T}"/>, or lend it to <see cref="Threads.Run"/>.
/// </summary>
public sealed class Channel<T>
{
    private readonly object _lock = new();
    private readonly Queue<T> _items = new();
    private readonly int _capacity;
    private bool _isComplete;

    /// <param name="capacity">How many items can wait. At least one.</param>
    public Channel(int capacity)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(capacity, 1);
        _capacity = capacity;
    }

    /// <summary>Waits until there is room, and gives the item away. After <see cref="Complete"/>, it does nothing and returns false.</summary>
    public bool Send(T item)
    {
        lock (_lock)
        {
            while (!_isComplete && _items.Count == _capacity)
            {
                Monitor.Wait(_lock);
            }

            if (_isComplete)
            {
                return false;
            }

            _items.Enqueue(item);
            Monitor.PulseAll(_lock);
            return true;
        }
    }

    /// <summary>Waits for an item. The result is false if there is none left and none can come any more.</summary>
    public bool Receive([MaybeNullWhen(false)] out T item)
    {
        lock (_lock)
        {
            while (!_isComplete && _items.Count == 0)
            {
                Monitor.Wait(_lock);
            }

            bool isReceived = _items.TryDequeue(out item);
            Monitor.PulseAll(_lock);
            return isReceived;
        }
    }

    /// <summary>Nothing can be sent any more. What waits can still be received. Calling it again changes nothing.</summary>
    public void Complete()
    {
        lock (_lock)
        {
            _isComplete = true;
            Monitor.PulseAll(_lock);
        }
    }
}
