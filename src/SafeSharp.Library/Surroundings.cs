namespace SafeSharp.Library;

/// <summary>What the system tells a program, see ADR-0045. The compiler replaces calls of these methods with functions of the runtime.</summary>
internal static class Surroundings
{
    public static long ArgumentCount() => 0;

    /// <summary>
    /// A byte of UTF-8 on Linux, a unit of UTF-16 on Windows, or -1 at the end of the argument. The position must not be after the end.
    /// </summary>
    public static long ArgumentUnit(int argument, int position) => -1;

    /// <summary>
    /// The same for an entry of the environment, or -2 if there is no such entry. On Linux, the next entry has the next number. On
    /// Windows, it is as many numbers further as the entry has units, and one more.
    /// </summary>
    public static long VariableUnit(int entry, int position) => -2;

    /// <summary>1 if two units of UTF-16 are the same in the name of a variable, and otherwise 0.</summary>
    public static long AreUnitsEqual(int left, int right) => 0;

    /// <summary>An array of empty strings.</summary>
    public static string[] EmptyTexts(int length) => new string[] { };

    public static long Timestamp() => 0;

    public static long TimestampFrequency() => 1;
}
