using System;
using System.Threading;

namespace SafeSharp;

/// <summary>An object that several threads can change, one after the other.</summary>
public sealed class Locked<T>
{
    private readonly object _lock = new();
    private T _value;

    public Locked(T value)
    {
        _value = value;
    }

    /// <summary>Waits until no other thread has the content, and gives it to <paramref name="change"/>. A thread that already has it fails.</summary>
    public void Change<TChange>(ref TChange change)
        where TChange : IChange<T>
    {
        Enter();
        change.Change(ref _value);
        Leave();
    }

    /// <summary>
    /// As <see cref="Change"/>, but first waits until <paramref name="attempt"/> can change the content.
    /// </summary>
    public void WaitFor<TAttempt>(ref TAttempt attempt)
        where TAttempt : IAttempt<T>
    {
        Enter();
        while (!attempt.CanChange(in _value))
        {
            Monitor.Wait(_lock);
        }

        attempt.Change(ref _value);
        Leave();
    }

    /// <summary>
    /// There is no <c>finally</c>: an exception ends the process, and until then no other thread may see a content that is only half
    /// changed. A native program ends in the same way.
    /// </summary>
    private void Enter()
    {
        if (Monitor.IsEntered(_lock))
        {
            throw new InvalidOperationException("this thread has already locked the object");
        }

        Monitor.Enter(_lock);
    }

    private void Leave()
    {
        Monitor.PulseAll(_lock);
        Monitor.Exit(_lock);
    }
}
