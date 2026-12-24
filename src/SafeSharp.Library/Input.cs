namespace SafeSharp.Library;

/// <summary>The input of the program. The compiler replaces calls of these methods with functions of the runtime.</summary>
internal static class Input
{
    /// <summary>As Console.Read of .NET.</summary>
    public static int Read() => -1;

    /// <summary>The next byte, which stays there, or -1 at the end.</summary>
    public static int Peek() => -1;

    /// <summary>From now on, no other thread can read, see ADR-0038.</summary>
    public static void LockInput()
    {
    }

    public static void UnlockInput()
    {
    }
}
