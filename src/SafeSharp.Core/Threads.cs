using System;
using System.Threading;

namespace SafeSharp;

/// <summary>Threads that end before the call that starts them returns.</summary>
public static class Threads
{
    /// <summary>As much as for a native program, so that both can call as deeply.</summary>
    private const int StackSize = 16 * 1024 * 1024;

    /// <summary>Calls <c>work.Run</c> on so many threads at the same time and waits for all of them.</summary>
    /// <remarks>An exception on any thread ends the process, as for every thread of .NET.</remarks>
    public static void Run<TWork, TShared>(int count, in TWork work, in TShared shared)
        where TWork : IWork<TShared>
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        var lent = new Lent<TWork, TShared>(work, shared);
        var threads = new Thread[count];
        for (int i = 0; i < count; i++)
        {
            int number = i;
            threads[i] = new Thread(() => lent.Work.Run(number, in lent.Shared), StackSize) { IsBackground = true };
            threads[i].Start();
        }

        foreach (var thread in threads)
        {
            thread.Join();
        }
    }

    private sealed class Lent<TWork, TShared>(TWork work, TShared shared)
    {
        public readonly TWork Work = work;
        public readonly TShared Shared = shared;
    }
}
