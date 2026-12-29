using System.Threading;

namespace SafeSharp;

/// <summary>A number that several threads can change at once. All threads see all changes in the same order.</summary>
public sealed class AtomicLong
{
    private long _value;

    public AtomicLong(long value)
    {
        _value = value;
    }

    public long Read() => Interlocked.Read(ref _value);

    /// <summary>Adds, without a check for overflow, and returns the new value.</summary>
    public long Add(long amount) => Interlocked.Add(ref _value, amount);

    /// <summary>Stores a value and returns the one before.</summary>
    public long Exchange(long value) => Interlocked.Exchange(ref _value, value);

    /// <summary>Stores a value if the number is as expected. Returns what it was before in both cases.</summary>
    public long CompareExchange(long value, long expected) => Interlocked.CompareExchange(ref _value, value, expected);
}
