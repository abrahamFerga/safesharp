using SafeSharp.Library;

namespace System;

/// <summary>As in .NET, the result is another one each time the program runs, so no program can depend on it. Both ways give the same one for the same values. See ADR-0052.</summary>
public struct HashCode
{
    private ulong _hash;

    public void Add<T>(T value)
    {
        _hash = Add(in value, _hash);
    }

    public int ToHashCode() => End(_hash);

    public static int Combine<T1>(T1 value1) => End(Add(in value1, 0));

    public static int Combine<T1, T2>(T1 value1, T2 value2) => End(Add(in value2, Add(in value1, 0)));

    public static int Combine<T1, T2, T3>(T1 value1, T2 value2, T3 value3) =>
        End(Add(in value3, Add(in value2, Add(in value1, 0))));

    public static int Combine<T1, T2, T3, T4>(T1 value1, T2 value2, T3 value3, T4 value4) =>
        End(Add(in value4, Add(in value3, Add(in value2, Add(in value1, 0)))));

    public static int Combine<T1, T2, T3, T4, T5>(T1 value1, T2 value2, T3 value3, T4 value4, T5 value5) =>
        End(Add(in value5, Add(in value4, Add(in value3, Add(in value2, Add(in value1, 0))))));

    public static int Combine<T1, T2, T3, T4, T5, T6>(T1 value1, T2 value2, T3 value3, T4 value4, T5 value5, T6 value6) =>
        End(Add(in value6, Add(in value5, Add(in value4, Add(in value3, Add(in value2, Add(in value1, 0)))))));

    /// <summary>The order of the values makes a difference. A new <see cref="HashCode"/> is zero, so the random number comes in here.</summary>
    private static ulong Add<T>(in T value, ulong hash)
    {
        ulong mixed = (hash ^ TextHash.Seed() ^ Values.Hash(in value)) * 0xFF51_AFD7_ED55_8CCD;
        return mixed ^ (mixed >> 32);
    }

    private static int End(ulong hash)
    {
        ulong mixed = hash ^ TextHash.Seed();
        return (int)(mixed ^ (mixed >> 32));
    }
}
