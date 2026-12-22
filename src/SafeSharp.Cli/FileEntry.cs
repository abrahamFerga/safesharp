using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace SafeSharp.Cli;

/// <summary>
/// The entry of a file in its folder on Windows: the attributes of the file itself and, for a reparse point, its reparse
/// tag, for which .NET has no public API. Read with kernel32's <c>FindFirstFileExW</c>, which opens the folder and reads
/// the entry, and does not open the file. <see cref="File.GetAttributes(string)"/> and
/// <see cref="Directory.Exists(string?)"/> open it, and so connect to a named pipe that a folder link leads to. Trusted
/// code at an ABI boundary (ADR-0015, "Hardening after the merge of steps 4, 7 and 8"). The layout of
/// <c>WIN32_FIND_DATAW</c> is that of <c>minwinbase.h</c> in the Windows SDK 10.0.26100.0. <c>FileEntryTests</c> checks
/// the size of the buffer and reads the entries of files whose attributes and tags are known.
/// </summary>
/// <param name="Attributes">The attributes of the file; of a link, those of the link and not of its target.</param>
/// <param name="ReparseTag">The reparse tag of the file, or 0 if it is no reparse point.</param>
internal readonly record struct FileEntry(FileAttributes Attributes, uint ReparseTag)
{
    /// <summary>
    /// <c>sizeof(WIN32_FIND_DATAW)</c>: the attributes, three <c>FILETIME</c> of two <c>DWORD</c> each, four more
    /// <c>DWORD</c>, then 260 and 14 characters of names; 4 + 24 + 16 + 520 + 28 bytes.
    /// </summary>
    internal const int FindDataSize = 592;

    /// <summary><c>offsetof(WIN32_FIND_DATAW, dwReserved0)</c>, the reparse tag if the file is a reparse point.</summary>
    internal const int TagOffset = 36;

    /// <summary><c>IO_REPARSE_TAG_MOUNT_POINT</c> of <c>winnt.h</c>: a junction.</summary>
    internal const uint MountPoint = 0xA0000003;

    /// <summary><c>IO_REPARSE_TAG_SYMLINK</c> of <c>winnt.h</c>: a symbolic link.</summary>
    internal const uint SymbolicLink = 0xA000000C;

    /// <summary><c>IO_REPARSE_TAG_AF_UNIX</c> of <c>winnt.h</c>: the file of a Unix domain socket.</summary>
    internal const uint UnixSocket = 0x80000023;

    /// <summary>
    /// <c>IO_REPARSE_TAG_LX_FIFO</c> of [MS-FSCC] 2.1.2.1, which <c>winnt.h</c> of the SDK 10.0.26100.0 does not define:
    /// the file that WSL makes for a FIFO on a Windows folder. WSL gave a FIFO this tag on 2026-12-21.
    /// </summary>
    internal const uint LinuxFifo = 0x80000024;

    /// <summary><c>IO_REPARSE_TAG_LX_CHR</c> of [MS-FSCC] 2.1.2.1: the file that WSL makes for a character device.</summary>
    internal const uint LinuxCharacterDevice = 0x80000025;

    /// <summary><c>IO_REPARSE_TAG_LX_BLK</c> of [MS-FSCC] 2.1.2.1: the file that WSL makes for a block device.</summary>
    internal const uint LinuxBlockDevice = 0x80000026;

    /// <summary>
    /// <c>FILE_ATTRIBUTE_REPARSE_POINT</c>. Without it, <c>dwReserved0</c> is undefined; kernel32 of Windows build 26300
    /// writes 0 there, also for a file with extended attributes, whose size the folder entry holds in the same place.
    /// </summary>
    private const int ReparsePointAttribute = 0x400;

    /// <summary><c>FindExInfoBasic</c>, which leaves out the short name.</summary>
    private const int BasicInformation = 1;

    /// <summary><c>FindExSearchNameMatch</c>.</summary>
    private const int NameMatch = 0;

    /// <summary><c>ERROR_FILE_NOT_FOUND</c> and <c>ERROR_PATH_NOT_FOUND</c>: no file, or no folder.</summary>
    private const int FileNotFound = 2, PathNotFound = 3;

    /// <summary><c>ERROR_ACCESS_DENIED</c>, which the call gives for a folder that the user may not list.</summary>
    private const int AccessDenied = 5;

    /// <summary><c>INVALID_HANDLE_VALUE</c>.</summary>
    private static readonly IntPtr InvalidHandle = new(-1);

    /// <summary>Binds the P/Invokes below to the kernel32 that the process has loaded (<see cref="NativeLibraries"/>).</summary>
    static FileEntry() => NativeLibraries.Bind();

    /// <summary>The managed and the marshalled size of the buffer that kernel32 writes; both must be <see cref="FindDataSize"/>.</summary>
    internal static (int Managed, int Marshalled) BufferSizes => (Unsafe.SizeOf<FindData>(), Marshal.SizeOf<FindData>());

    /// <summary>Whether the file is a folder, also a folder link or a junction, which have the attribute themselves.</summary>
    public bool IsDirectory => (Attributes & FileAttributes.Directory) != 0;

    /// <summary>
    /// The entry of the file that the full path <paramref name="fullPath"/> names, without following a link at its end,
    /// or null if there is no file. A name with a wildcard of <c>FindFirstFileExW</c> (<c>* ? &lt; &gt; "</c>) is null
    /// without a call, because no file has such a name and the call would match other files.
    /// </summary>
    /// <exception cref="IOException">
    /// Any other error, or this host is not Windows. The call reads the folder, so it needs the right to list it, which
    /// creating a file there does not; the message then names that folder.
    /// </exception>
    public static FileEntry? Of(string fullPath)
    {
        if (!OperatingSystem.IsWindows())
        {
            throw new IOException($"cannot read the folder entry of '{fullPath}' on {RuntimeInformation.OSDescription}");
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
            string message = $"cannot check '{fullPath}': {Marshal.GetPInvokeErrorMessage(error)}";
            return error switch
            {
                FileNotFound or PathNotFound => null,
                AccessDenied => throw new IOException(
                    $"{message} The check needs the right to list the folder '{Path.GetDirectoryName(fullPath)}'."),
                _ => throw new IOException(message),
            };
        }

        FindClose(handle);
        bool reparsePoint = (data.Attributes & ReparsePointAttribute) != 0;
        return new FileEntry((FileAttributes)data.Attributes, reparsePoint ? data.Tag : 0);
    }

    /// <summary>
    /// The path with the prefix <c>\\?\</c>, or <c>\\?\UNC\</c> for a network path, which lifts the limit of 260
    /// characters. Every path gets it, where .NET's own file APIs add it only to long paths; that makes no difference here,
    /// because <see cref="Path.GetFullPath(string)"/> has already removed <c>.</c>, <c>..</c> and what the prefix would keep
    /// literally, and has turned <c>//?/</c> into <c>\\?\</c>. Device paths keep their prefix.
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
