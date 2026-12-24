using System.Collections.Immutable;

namespace SafeSharp.Frontend.Roslyn;

/// <summary>A set of integers, as sorted ranges that neither overlap nor touch, see ADR-0039.</summary>
internal sealed class ValueRanges
{
    private ValueRanges(ImmutableArray<(Int128 First, Int128 Last)> ranges) => Ranges = ranges;

    public static ValueRanges Empty { get; } = new([]);

    public ImmutableArray<(Int128 First, Int128 Last)> Ranges { get; }

    public bool IsEmpty => Ranges.IsEmpty;

    /// <summary>Empty if the first value is larger than the last one.</summary>
    public static ValueRanges Of(Int128 first, Int128 last) => first > last ? Empty : new([(first, last)]);

    public ValueRanges Or(ValueRanges other)
    {
        var merged = ImmutableArray.CreateBuilder<(Int128 First, Int128 Last)>();
        foreach (var range in Ranges.Concat(other.Ranges).OrderBy(r => r.First))
        {
            if (merged.Count > 0 && range.First <= merged[^1].Last + 1)
            {
                merged[^1] = (merged[^1].First, Int128.Max(merged[^1].Last, range.Last));
            }
            else
            {
                merged.Add(range);
            }
        }

        return new(merged.ToImmutable());
    }

    public ValueRanges And(ValueRanges other)
    {
        var common = ImmutableArray.CreateBuilder<(Int128 First, Int128 Last)>();
        for (int i = 0, j = 0; i < Ranges.Length && j < other.Ranges.Length;)
        {
            var (a, b) = (Ranges[i], other.Ranges[j]);
            var (first, last) = (Int128.Max(a.First, b.First), Int128.Min(a.Last, b.Last));
            if (first <= last)
            {
                common.Add((first, last));
            }

            if (a.Last < b.Last)
            {
                i++;
            }
            else
            {
                j++;
            }
        }

        return new(common.ToImmutable());
    }

    /// <summary>The values of this set that are not in another one.</summary>
    public ValueRanges Except(ValueRanges other)
    {
        var rest = ImmutableArray.CreateBuilder<(Int128 First, Int128 Last)>();
        int next = 0;
        foreach (var (first, last) in Ranges)
        {
            while (next < other.Ranges.Length && other.Ranges[next].Last < first)
            {
                next++;
            }

            var start = first;
            for (int i = next; i < other.Ranges.Length && other.Ranges[i].First <= last; i++)
            {
                if (other.Ranges[i].First > start)
                {
                    rest.Add((start, other.Ranges[i].First - 1));
                }

                start = other.Ranges[i].Last + 1;
            }

            if (start <= last)
            {
                rest.Add((start, last));
            }
        }

        return new(rest.ToImmutable());
    }

    public bool Contains(Int128 value) => Ranges.Any(r => r.First <= value && value <= r.Last);
}
