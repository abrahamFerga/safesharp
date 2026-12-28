using SafeSharp.Library;

namespace System.Diagnostics;

/// <summary>ADR-0045. Without the members that give a TimeSpan.</summary>
public sealed class Stopwatch
{
    /// <summary>The time of all measurements before the current one.</summary>
    private long _elapsed;
    private long _start;
    private bool _isRunning;

    public Stopwatch()
    {
    }

    public bool IsRunning => _isRunning;

    public long ElapsedTicks => _isRunning ? _elapsed + (Surroundings.Timestamp() - _start) : _elapsed;

    public long ElapsedMilliseconds
    {
        get
        {
            long ticks = ElapsedTicks;
            long frequency = Surroundings.TimestampFrequency();
            return ticks / frequency * 1000 + ticks % frequency * 1000 / frequency;
        }
    }

    public static Stopwatch StartNew()
    {
        var watch = new Stopwatch();
        watch.Start();
        return watch;
    }

    public static long GetTimestamp() => Surroundings.Timestamp();

    public void Start()
    {
        if (!_isRunning)
        {
            _start = Surroundings.Timestamp();
            _isRunning = true;
        }
    }

    public void Stop()
    {
        if (_isRunning)
        {
            _elapsed += Surroundings.Timestamp() - _start;
            _isRunning = false;
        }
    }

    public void Reset()
    {
        _elapsed = 0;
        _isRunning = false;
    }

    public void Restart()
    {
        _elapsed = 0;
        _start = Surroundings.Timestamp();
        _isRunning = true;
    }
}
