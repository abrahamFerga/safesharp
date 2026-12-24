using System;
using System.Threading;

namespace SafeSharp;

/// <summary>An object that several threads can change, one after the other.</summary>
public sealed class Locked<T>
{
    private readonly Lock _lock = new();
    private T _value;

    public Locked(T value)
    {
        _value = value;
    }

    /// <summary>Waits until no other thread has the content, and gives it to <paramref name="change"/>. A thread that already has it fails.</summary>
    public void Change<TChange>(ref TChange change)
        where TChange : IChange<T>
    {
        if (_lock.IsHeldByCurrentThread)
        {
            throw new InvalidOperationException("this thread has already locked the object");
        }

        lock (_lock)
        {
            change.Change(ref _value);
        }
    }
}
