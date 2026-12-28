namespace SafeSharp.Library;

/// <summary>
/// What the library has to know about values of any type. The compiler replaces calls of these methods, for each type with
/// other code. They have no counterpart in .NET.
/// </summary>
internal static class Values
{
    /// <summary>Whether T is a type of objects or contains strings, which have to be freed. All other methods here are only for values and strings.</summary>
    public static bool IsOwner<T>() => true;

    /// <summary>Whether the values are equal for EqualityComparer&lt;T&gt;.Default of .NET.</summary>
    public static bool AreEqual<T>(T left, T right) => false;

    /// <summary>A number that is the same for equal values, and different for most others.</summary>
    public static ulong Hash<T>(T value) => 0;

    /// <summary>Whether the first value comes before the second one for Comparer&lt;T&gt;.Default of .NET.</summary>
    public static bool IsLess<T>(T left, T right) => false;

    /// <summary>An array of empty strings. A program cannot create an array of strings without its elements, see ADR-0043.</summary>
    public static string[] NewTexts(int length)
    {
        var texts = new string[length];
        for (int i = 0; i < length; i++)
        {
            texts[i] = "";
        }

        return texts;
    }
}
