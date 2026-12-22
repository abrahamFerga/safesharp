using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace SafeSharp.Cli;

/// <summary>
/// The device and inode of a file, on Linux x64 with glibc. .NET has no public API for them, so this is a P/Invoke of
/// glibc's <c>stat</c> and <c>fstat</c>: trusted code at an ABI boundary (ADR-0015, "Implementation of step 7"). Only
/// <c>st_dev</c>, <c>st_ino</c> and the type bits of <c>st_mode</c> are read. Their layout is that of
/// <c>bits/struct_stat.h</c> on x86-64, which was checked against the headers with gcc and is checked again by
/// <c>FileIdentityTests</c> on every Linux run. Anything this code cannot do (another system or processor, a C library
/// without the two functions) fails closed.
/// </summary>
internal readonly record struct FileIdentity(ulong Device, ulong Inode)
{
    /// <summary><c>sizeof(struct stat)</c> of glibc on x86-64, with or without <c>_FILE_OFFSET_BITS=64</c>.</summary>
    internal const int StatSize = 144;

    /// <summary><c>offsetof(struct stat, st_dev)</c>; <c>dev_t</c> has 8 bytes.</summary>
    internal const int DeviceOffset = 0;

    /// <summary><c>offsetof(struct stat, st_ino)</c>; <c>ino_t</c> has 8 bytes.</summary>
    internal const int InodeOffset = 8;

    /// <summary><c>offsetof(struct stat, st_mode)</c>; <c>mode_t</c> has 4 bytes.</summary>
    internal const int ModeOffset = 24;

    /// <summary><c>S_IFMT</c>: the bits of <c>st_mode</c> that give the type of the file, see <see cref="FileType"/>.</summary>
    internal const int TypeBits = 0xF000;

    /// <summary>
    /// The soname of glibc, which the process has loaded already. Not "libc": libc.so is a linker script on Debian and
    /// Ubuntu. <c>stat</c> and <c>fstat</c> are exported since glibc 2.33; before, they were wrappers in
    /// libc_nonshared.a around <c>__xstat</c> and <c>__fxstat</c>.
    /// </summary>
    private const string Glibc = "libc.so.6";

    /// <summary><c>ENOENT</c> on Linux.</summary>
    private const int NoSuchFile = 2;

    /// <summary>
    /// Binds the P/Invokes below to the glibc that the process has loaded. Without this, .NET would first search the
    /// folder of the assembly and every folder of native files that the host names, and a libc.so.6 there would replace
    /// stat and fstat. NativeLibrary.Load with a bare name is dlopen, which returns the library that is loaded already.
    /// </summary>
    static FileIdentity() =>
        NativeLibrary.SetDllImportResolver(
            typeof(FileIdentity).Assembly,
            (name, _, _) => name == Glibc ? NativeLibrary.Load(Glibc) : IntPtr.Zero);

    /// <summary>The managed and the marshalled size of the buffer that the C library writes; both must be <see cref="StatSize"/>.</summary>
    internal static (int Managed, int Marshalled) BufferSizes => (Unsafe.SizeOf<Stat>(), Marshal.SizeOf<Stat>());

    /// <summary>The file that <paramref name="path"/> names, after following symbolic links, or null if there is none.</summary>
    /// <exception cref="IOException">Any other error, or this host is not Linux x64.</exception>
    public static FileIdentity? OfPath(string path) => StatusOfPath(path)?.Identity;

    /// <summary>
    /// The file that <paramref name="path"/> names, after following symbolic links, with its type, from one call of
    /// <c>stat</c>; or null if there is none.
    /// </summary>
    /// <exception cref="IOException">Any other error, or this host is not Linux x64.</exception>
    public static FileStatus? StatusOfPath(string path)
    {
        RequireLinuxX64();
        if (path.Contains('\0'))
        {
            // The C string would end at the null character and name another file.
            throw new IOException($"cannot check '{path}': the path contains a null character");
        }

        int result;
        Stat buffer;
        try
        {
            result = StatPath(path, out buffer);
        }
        catch (Exception exception) when (exception is DllNotFoundException or EntryPointNotFoundException)
        {
            throw Unavailable(exception);
        }

        if (result == 0)
        {
            return new FileStatus(new FileIdentity(buffer.Device, buffer.Inode), (FileType)(buffer.Mode & TypeBits));
        }

        int error = Marshal.GetLastPInvokeError();
        return error == NoSuchFile ? null : throw new IOException($"cannot check '{path}': {Marshal.GetPInvokeErrorMessage(error)}");
    }

    /// <summary>The file that <paramref name="handle"/> has open.</summary>
    /// <exception cref="IOException">Any error, or this host is not Linux x64.</exception>
    public static FileIdentity OfHandle(SafeFileHandle handle)
    {
        RequireLinuxX64();
        bool referenced = false;
        try
        {
            // Keeps the descriptor from being closed and reused by another file during the call.
            handle.DangerousAddRef(ref referenced);
            int descriptor = checked((int)handle.DangerousGetHandle());
            if (StatHandle(descriptor, out var buffer) == 0)
            {
                return new FileIdentity(buffer.Device, buffer.Inode);
            }

            int error = Marshal.GetLastPInvokeError();
            throw new IOException($"cannot check the open source file: {Marshal.GetPInvokeErrorMessage(error)}");
        }
        catch (Exception exception) when (exception is DllNotFoundException or EntryPointNotFoundException)
        {
            throw Unavailable(exception);
        }
        finally
        {
            if (referenced)
            {
                handle.DangerousRelease();
            }
        }
    }

    private static void RequireLinuxX64()
    {
        if (!OperatingSystem.IsLinux() || RuntimeInformation.ProcessArchitecture != Architecture.X64)
        {
            throw new IOException(
                $"cannot check the output file on {RuntimeInformation.OSDescription} {RuntimeInformation.ProcessArchitecture}");
        }
    }

    private static IOException Unavailable(Exception exception) =>
        new($"cannot check the output file: {Glibc} has no stat or fstat ({exception.Message})");

    /// <summary>The fields of glibc's <c>struct stat</c> on x86-64 that are read, in a buffer of its full size.</summary>
    [StructLayout(LayoutKind.Explicit, Size = StatSize)]
    private struct Stat
    {
#pragma warning disable CS0649 // Written by the C library through the out parameter.
        [FieldOffset(DeviceOffset)]
        public ulong Device;

        [FieldOffset(InodeOffset)]
        public ulong Inode;

        [FieldOffset(ModeOffset)]
        public int Mode;
#pragma warning restore CS0649
    }

    /// <summary>Follows symbolic links. Paths are UTF-8, as for every file API of .NET on Linux.</summary>
    [DllImport(Glibc, EntryPoint = "stat", ExactSpelling = true, SetLastError = true)]
    private static extern int StatPath([MarshalAs(UnmanagedType.LPUTF8Str)] string path, out Stat buffer);

    [DllImport(Glibc, EntryPoint = "fstat", ExactSpelling = true, SetLastError = true)]
    private static extern int StatHandle(int descriptor, out Stat buffer);
}

/// <summary>The identity of a file and its type, from one call of <c>stat</c>.</summary>
internal readonly record struct FileStatus(FileIdentity Identity, FileType Type);

/// <summary>
/// The type of a file: the bits <c>S_IFMT</c> of <c>st_mode</c>, with the values of <c>bits/stat.h</c>, which Linux uses on
/// every processor. <c>FileIdentityTests</c> compares them with the headers of the host. Any other value is a type that
/// this list does not name, and is refused like every type but <see cref="Regular"/>.
/// </summary>
internal enum FileType
{
    /// <summary><c>S_IFIFO</c>, a named pipe.</summary>
    Fifo = 0x1000,

    /// <summary><c>S_IFCHR</c>.</summary>
    CharacterDevice = 0x2000,

    /// <summary><c>S_IFDIR</c>.</summary>
    Directory = 0x4000,

    /// <summary><c>S_IFBLK</c>.</summary>
    BlockDevice = 0x6000,

    /// <summary><c>S_IFREG</c>.</summary>
    Regular = 0x8000,

    /// <summary><c>S_IFLNK</c>. <c>stat</c> follows symbolic links, so it never reports one.</summary>
    SymbolicLink = 0xA000,

    /// <summary><c>S_IFSOCK</c>.</summary>
    Socket = 0xC000,
}
