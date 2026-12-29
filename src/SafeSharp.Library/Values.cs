namespace SafeSharp.Library;

/// <summary>
/// What the library has to know about values of any type. The compiler replaces calls of these methods, for each type with
/// other code. They have no counterpart in .NET.
/// </summary>
/// <remarks>For a type of the program with an order, equality or hash of its own, that code calls its methods, see ADR-0052.</remarks>
internal static class Values
{
    /// <summary>Whether T is a type of objects or contains strings, which have to be freed.</summary>
    public static bool IsOwner<T>() => true;

    /// <summary>Whether a value is null, which only an object or a string can be.</summary>
    public static bool IsNull<T>(in T? value) => false;

    /// <summary>Whether T is <c>U?</c> for a type of values. It has no <c>IComparable&lt;T&gt;</c>.</summary>
    public static bool IsNullableValue<T>() => false;

    /// <summary>Whether a value is NaN, which only a floating-point number can be.</summary>
    public static bool IsNotANumber<T>(in T? value) => false;

    /// <summary>Whether the values are equal for EqualityComparer&lt;T&gt;.Default of .NET.</summary>
    /// <param name="left">What is in the collection. .NET calls its <c>Equals</c>.</param>
    public static bool AreEqual<T>(in T? left, in T? right) => false;

    /// <summary>A number that is the same for equal values, and different for most others.</summary>
    public static ulong Hash<T>(in T? value) => 0;

    /// <summary>What <c>value.GetHashCode()</c> returns, or zero for null.</summary>
    public static int CodeOf<T>(in T? value) => 0;

    /// <summary>Whether <see cref="Hash"/> comes from the program, so that equal values can have different ones.</summary>
    public static bool HasOwnHash<T>() => false;

    /// <summary>What <c>left.CompareTo(right)</c> returns.</summary>
    /// <param name="left">Not null.</param>
    public static int Compare<T>(in T? left, in T? right) => 0;
}
