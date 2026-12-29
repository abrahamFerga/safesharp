using System;
using SafeSharp;

interface ISource
{
    [System.Diagnostics.Contracts.Pure]
    ReadOnlySpan<int> Read();

    Span<int> Change();
}

sealed class Source : ISource
{
    private int[] _numbers = { 1, 2 };

    public ReadOnlySpan<int> Read() => _numbers;

    public Span<int> Change() => _numbers;
}

static class Program
{
    static int Main()
    {
        ISource source = new Source();
        ReadOnlySpan<int> span = source.Read();
        source.Change()[0] = 3;
        return span[0];
    }
}
