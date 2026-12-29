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

    public int ToHashCode() => CodeMixer.End(_hash);

    public static int Combine<T1>(T1 value1) => CodeMixer.End(Add(in value1, 0));

    public static int Combine<T1, T2>(T1 value1, T2 value2) => CodeMixer.End(Add(in value2, Add(in value1, 0)));

    public static int Combine<T1, T2, T3>(T1 value1, T2 value2, T3 value3) =>
        CodeMixer.End(Add(in value3, Add(in value2, Add(in value1, 0))));

    public static int Combine<T1, T2, T3, T4>(T1 value1, T2 value2, T3 value3, T4 value4) =>
        CodeMixer.End(Add(in value4, Add(in value3, Add(in value2, Add(in value1, 0)))));

    public static int Combine<T1, T2, T3, T4, T5>(T1 value1, T2 value2, T3 value3, T4 value4, T5 value5) =>
        CodeMixer.End(Add(in value5, Add(in value4, Add(in value3, Add(in value2, Add(in value1, 0))))));

    public static int Combine<T1, T2, T3, T4, T5, T6>(T1 value1, T2 value2, T3 value3, T4 value4, T5 value5, T6 value6) =>
        CodeMixer.End(Add(in value6, Add(in value5, Add(in value4, Add(in value3, Add(in value2, Add(in value1, 0)))))));

    public static int Combine<T1, T2, T3, T4, T5, T6, T7>(T1 value1, T2 value2, T3 value3, T4 value4, T5 value5, T6 value6, T7 value7) =>
        CodeMixer.End(Add(in value7, Add(in value6, Add(in value5, Add(in value4, Add(in value3, Add(in value2, Add(in value1, 0))))))));

    public static int Combine<T1, T2, T3, T4, T5, T6, T7, T8>(T1 value1, T2 value2, T3 value3, T4 value4, T5 value5, T6 value6, T7 value7, T8 value8) =>
        CodeMixer.End(Add(in value8, Add(in value7, Add(in value6, Add(in value5, Add(in value4, Add(in value3, Add(in value2, Add(in value1, 0)))))))));

    private static ulong Add<T>(in T value, ulong hash) => CodeMixer.Add(hash, Values.CodeOf(in value));
}
