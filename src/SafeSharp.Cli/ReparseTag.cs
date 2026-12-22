using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace SafeSharp.Cli;

/// <summary>
/// The reparse tag of a file on Windows. .NET has no public API for it, so this is a P/Invoke of kernel32's
/// <c>FindFirstFileExW</c>, which reads the entry of the file in its folder and does not open the file: trusted code at an
/// ABI boundary (ADR-0015, "Hardening after the merge of steps 4, 7 and 8"). The layout of <c>WIN32_FIND_DATAW</c> is that
/// of <c>minwinbase.h</c> in the Windows SDK 10.0.26100.0. <c>ReparseTagTests</c> checks the size of the buffer and reads
/// the tags of a junction and of a Unix domain socket, which a tag read from another offset would not both give.
/// </summary>
internal static class ReparseTag
{
    /// <summary>
    /// <c>sizeof(WIN32_FIND_DATAW)</c>: the attributes, three <c>FILETIME</c> of two <c>DWORD</c> each, four more
    /// <c>DWORD</c>, then 260 and 14 characters of names; 4 + 24 + 16 + 520 + 28 bytes.
    /// </summary>
    internal const int FindDataSize = 592;

    /// <summary><c>offsetof(WIN32_FIND_DATAW, dwReserved0)</c>, the reparse tag if the file is a reparse point.</summary>
    internal const int TagOffset = 36;

    /// <summary><c>IO_REPARSE_TAG_AF_UNIX</c> of <c>winnt.h</c>: the file of a Unix domain socket.</summary>
    internal const uint UnixSocket = 0x80000023;

    /// <summary><c>IO_REPARSE_TAG_MOUNT_POINT</c> of <c>winnt.h</c>: a junction.</summary>
    internal const uint MountPoint = 0xA0000003;

    /// <summary><c>FILE_ATTRIBUTE_REPARSE_POINT</c>. Without it, <c>dwReserved0</c> is undefined.</summary>
    private const int ReparsePointAttribute = 0x400;

    /// <summary><c>FindExInfoBasic</c>, which leaves out the short name.</summary>
    private const int BasicInformation = 1;

    /// <summary><c>FindExSearchNameMatch</c>.</summary>
    private const int NameMatch = 0;

    /// <summary><c>ERROR_FILE_NOT_FOUND</c> and <c>ERROR_PATH_NOT_FOUND</c>: no file, or no folder.</summary>
    private const int FileNotFound = 2, PathNotFound = 3;

    /// <summary><c>INVALID_HANDLE_VALUE</c>.</summary>
    private static readonly IntPtr InvalidHandle = new(-1);

    /// <summary>Binds the P/Invokes below to the kernel32 that the process has loaded (<see cref="NativeLibraries"/>).</summary>
    static ReparseTag() => NativeLibraries.Bind();

    /// <summary>The managed and the marshalled size of the buffer that kernel32 writes; both must be <see cref="FindDataSize"/>.</summary>
    internal static (int Managed, int Marshalled) BufferSizes => (Unsafe.SizeOf<FindData>(), Marshal.SizeOf<FindData>());

    /// <summary>
    /// The reparse tag of the file that the full path <paramref name="fullPath"/> names, without following a link at its
    /// end: 0 if the file is no reparse point, and null if there is no file. A name with a wildcard of
    /// <c>FindFirstFileExW</c> (<c>* ? &lt; &gt; "</c>) is null without a call, because no file has such a name and the
    /// call would match other files.
    /// </summary>
    /// <exception cref="IOException">Any other error, or this host is not Windows.</exception>
    public static uint? Of(string fullPath)
    {
        if (!OperatingSystem.IsWindows())
        {
            throw new IOException($"cannot read the reparse tag of '{fullPath}' on {RuntimeInformation.OSDescription}");
        }

        if (fullPath.Contains('\0'))
        {
            // The C string would end at the null character and name another file.
            throw new IOException($"cannot check '{fullPath}': the path contains a null character");
        }

        if (Path.GetFileName(fullPath).AsSpan().IndexOfAny("*?<>\"") >= 0)
        {
            return null;
        }

        IntPtr handle = FindFirstFile(Extended(fullPath), BasicInformation, out var data, NameMatch, IntPtr.Zero, 0);
        if (handle == InvalidHandle)
        {
            int error = Marshal.GetLastPInvokeError();
            return error is FileNotFound or PathNotFound
                ? null
                : throw new IOException($"cannot check '{fullPath}': {Marshal.GetPInvokeErrorMessage(error)}");
        }

        FindClose(handle);
        return (data.Attributes & ReparsePointAttribute) != 0 ? data.Tag : 0;
    }

    /// <summary>
    /// The path with the prefix <c>\\?\</c>, which lifts the limit of 260 characters, as .NET's own file APIs do for long
    /// paths. <see cref="Path.GetFullPath(string)"/> has already removed <c>.</c>, <c>..</c> and what the prefix would keep
    /// literally. Device paths keep their prefix.
    /// </summary>
    private static string Extended(string fullPath) =>
        fullPath.StartsWith(@"\\?\", StringComparison.Ordinal)
        || fullPath.StartsWith(@"\\.\", StringComparison.Ordinal)
        || fullPath.StartsWith(@"\??\", StringComparison.Ordinal)
            ? fullPath
            : fullPath.StartsWith(@"\\", StringComparison.Ordinal)
                ? $@"\\?\UNC\{fullPath[2..]}"
                : $@"\\?\{fullPath}";

    /// <summary>The fields of <c>WIN32_FIND_DATAW</c> that are read, in a buffer of its full size.</summary>
    [StructLayout(LayoutKind.Explicit, Size = FindDataSize)]
    private struct FindData
    {
#pragma warning disable CS0649 // Written by kernel32 through the out parameter.
        [FieldOffset(0)]
        public int Attributes;

        [FieldOffset(TagOffset)]
        public uint Tag;
#pragma warning restore CS0649
    }

    [DllImport(NativeLibraries.Kernel32, EntryPoint = "FindFirstFileExW", ExactSpelling = true, SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern IntPtr FindFirstFile(
        string fileName, int infoLevel, out FindData data, int searchOp, IntPtr searchFilter, int additionalFlags);

    [DllImport(NativeLibraries.Kernel32, EntryPoint = "FindClose", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool FindClose(IntPtr handle);
}
