namespace SafeSharp.Library;

/// <summary>
/// What the library has to know about values of any type. The compiler replaces calls of these methods, for each type with
/// other code. They have no counterpart in .NET.
/// </summary>
internal static class Values
{
    /// <summary>Whether the values are equal for EqualityComparer&lt;T&gt;.Default of .NET.</summary>
    public static bool AreEqual<T>(T left, T right)
        where T : unmanaged => false;

    /// <summary>A number that is the same for equal values, and different for most others.</summary>
    public static ulong Hash<T>(T value)
        where T : unmanaged => 0;

    /// <summary>Whether the first value comes before the second one for Comparer&lt;T&gt;.Default of .NET.</summary>
    public static bool IsLess<T>(T left, T right)
        where T : unmanaged => false;
}
