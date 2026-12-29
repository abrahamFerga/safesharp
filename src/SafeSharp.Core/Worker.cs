using System;
using System.Threading;

namespace SafeSharp;

/// <summary>A thread that <see cref="Threads.Start"/> has started. Closing it, which only <c>using</c> does, waits until the thread ends.</summary>
public sealed class Worker : IDisposable
{
    private readonly Thread _thread;

    internal Worker(Thread thread)
    {
        _thread = thread;
    }

    /// <summary>Waits until the thread ends.</summary>
    public void Dispose() => _thread.Join();
}
