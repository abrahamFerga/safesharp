namespace SafeSharp.Library;

/// <summary>
/// Files as the system knows them, see ADR-0036. The compiler replaces calls of these methods with functions of the runtime. A
/// negative result is the negated error code of the system.
/// </summary>
internal static class Files
{
    /// <param name="path">What <see cref="Paths.ForSystem"/> gives.</param>
    /// <param name="isNew">A constant. Whether to write the file, without what it had, instead of reading it.</param>
    public static long OpenFile(in byte[] path, bool isNew) => -1;

    /// <summary>The number of bytes, or 0 at the end.</summary>
    public static int ReadFile(long handle, ref byte[] buffer, int start, int count) => -1;

    /// <summary>The number of bytes that the system took, which can be less than all.</summary>
    public static int WriteFile(long handle, in byte[] buffer, int start, int count) => -1;
}
