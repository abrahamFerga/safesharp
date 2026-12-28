namespace SafeSharp.Library;

/// <summary>The compiler replaces calls of these methods with the end of the program and a message.</summary>
internal static class Failure
{
    public static void ArgumentOutOfRange() { }

    public static void InvalidArgument() { }

    public static void EmptyCollection() { }

    public static void KeyNotFound() { }

    public static void ArithmeticOverflow() { }

    public static void NotANumber() { }

    public static void InvalidFormat() { }

    public static void NoResultValue() { }

    public static void NoResultError() { }

    public static void NoOptionValue() { }
}
