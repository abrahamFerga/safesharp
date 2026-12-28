using SafeSharp.Library;

namespace System;

/// <summary>As in .NET, the result is another one each time the program runs, so no program can depend on it. See ADR-0052.</summary>
public struct HashCode
{
    private ulong _hash;

    public void Add<T>(T value)
    {
        _hash = Add(in value, _hash);
    }

    public int ToHashCode() => End(_hash ^ TextHash.Seed());

    public static int Combine<T1>(T1 value1) => End(Add(in value1, TextHash.Seed()));

    public static int Combine<T1, T2>(T1 value1, T2 value2) => End(Add(in value2, Add(in value1, TextHash.Seed())));

    public static int Combine<T1, T2, T3>(T1 value1, T2 value2, T3 value3) =>
        End(Add(in value3, Add(in value2, Add(in value1, TextHash.Seed()))));

    public static int Combine<T1, T2, T3, T4>(T1 value1, T2 value2, T3 value3, T4 value4) =>
        End(Add(in value4, Add(in value3, Add(in value2, Add(in value1, TextHash.Seed())))));

    public static int Combine<T1, T2, T3, T4, T5>(T1 value1, T2 value2, T3 value3, T4 value4, T5 value5) =>
        End(Add(in value5, Add(in value4, Add(in value3, Add(in value2, Add(in value1, TextHash.Seed()))))));

    public static int Combine<T1, T2, T3, T4, T5, T6>(T1 value1, T2 value2, T3 value3, T4 value4, T5 value5, T6 value6) =>
        End(Add(in value6, Add(in value5, Add(in value4, Add(in value3, Add(in value2, Add(in value1, TextHash.Seed())))))));

    /// <summary>The order of the values makes a difference.</summary>
    private static ulong Add<T>(in T value, ulong hash)
    {
        ulong mixed = (hash ^ Values.Hash(in value)) * 0xFF51_AFD7_ED55_8CCD;
        return mixed ^ (mixed >> 32);
    }

    private static int End(ulong hash) => (int)(hash ^ (hash >> 32));
}
