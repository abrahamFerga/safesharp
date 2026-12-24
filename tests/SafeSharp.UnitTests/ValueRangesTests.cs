using SafeSharp.Frontend.Roslyn;

namespace SafeSharp.UnitTests;

/// <summary>Sets of integers against a set that has each value of a small range by itself, see ADR-0039.</summary>
public class ValueRangesTests
{
    private const int Size = 12;

    [Fact]
    public void Operations_agree_with_sets_of_single_values()
    {
        var random = new Random(1);
        for (int i = 0; i < 20_000; i++)
        {
            var (a, left) = Any(random);
            var (b, right) = Any(random);
            Check(a.Or(b), left | right);
            Check(a.And(b), left & right);
            Check(a.Except(b), left & ~right);
        }
    }

    [Fact]
    public void Ends_of_the_largest_types_do_not_overflow()
    {
        var all = ValueRanges.Of(long.MinValue, ulong.MaxValue);
        var middle = ValueRanges.Of(long.MinValue + (Int128)1, ulong.MaxValue - (Int128)1);
        Assert.Equal([(long.MinValue, long.MinValue), (ulong.MaxValue, ulong.MaxValue)], all.Except(middle).Ranges);
        Assert.True(all.Except(all).IsEmpty);
        Assert.True(ValueRanges.Of(1, 0).IsEmpty);
        Assert.Equal([(long.MinValue, ulong.MaxValue)], all.Except(middle).Or(middle).Ranges);
    }

    private static (ValueRanges Ranges, int Bits) Any(Random random)
    {
        var ranges = ValueRanges.Empty;
        int bits = 0;
        for (int i = random.Next(4); i > 0; i--)
        {
            int first = random.Next(Size);
            int last = random.Next(first, Size);
            ranges = ranges.Or(ValueRanges.Of(first, last));
            for (int value = first; value <= last; value++)
            {
                bits |= 1 << value;
            }
        }

        return (ranges, bits);
    }

    private static void Check(ValueRanges actual, int expected)
    {
        for (int value = -1; value <= Size; value++)
        {
            Assert.Equal(value >= 0 && (expected >> value & 1) == 1, actual.Contains(value));
        }

        // Sorted, not empty, and with a gap between any two.
        Assert.All(actual.Ranges, r => Assert.True(r.First <= r.Last));
        Assert.All(actual.Ranges.Zip(actual.Ranges.Skip(1)), p => Assert.True(p.First.Last + 1 < p.Second.First));
    }
}
