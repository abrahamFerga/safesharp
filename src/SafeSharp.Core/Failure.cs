using System;

namespace SafeSharp.Library;

/// <summary>What the methods of the same names in SafeSharp.Library do on .NET, see ADR-0028, section 6.</summary>
internal static class Failure
{
    public static void NoResultValue() => throw new InvalidOperationException("result has no value");

    public static void NoResultError() => throw new InvalidOperationException("result has no error");

    public static void NoOptionValue() => throw new InvalidOperationException("option has no value");
}
