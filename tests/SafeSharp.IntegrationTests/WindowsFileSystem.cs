using System.ComponentModel;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace SafeSharp.IntegrationTests;

/// <summary>
/// Files of Windows that the tests of the output path need and that .NET cannot make: reparse points with the tags that
/// WSL gives to a FIFO and to devices, and a junction to any NT path, such as the namespace of named pipes, which mklink
/// refuses. FSCTL_SET_REPARSE_POINT needs no administrator for these tags. Tried on 2026-12-21: WSL itself, through a
/// bind mount of Docker Desktop, gave 0x80000024 to a FIFO, 0x80000025 to a character device and 0x80000026 to a block
/// device, the values of [MS-FSCC] 2.1.2.1, with the attributes Archive and ReparsePoint and no data.
/// </summary>
internal static class WindowsFileSystem
{
    internal const uint LinuxFifo = 0x80000024;
    internal const uint LinuxCharacterDevice = 0x80000025;
    internal const uint LinuxBlockDevice = 0x80000026;
    private const uint MountPoint = 0xA0000003;

    private const uint GenericWrite = 0x40000000;
    private const uint ShareAll = 7;
    private const uint OpenExisting = 3;
    private const uint BackupSemantics = 0x02000000;
    private const uint OpenReparsePoint = 0x00200000;
    private const uint SetReparsePoint = 0x000900A4;

    /// <summary>An empty file at <paramref name="path"/> with the Microsoft reparse tag <paramref name="tag"/> and no data.</summary>
    internal static void MakeTaggedFile(string path, uint tag)
    {
        File.WriteAllBytes(path, []);
        Set(path, tag, []);
    }

    /// <summary>
    /// An empty folder at <paramref name="link"/> that is a junction to the NT path <paramref name="target"/>, such as
    /// <c>\??\pipe\</c>. The data of a mount point: the offsets and lengths of the substitute name and of the print name,
    /// then both names, each with a null character; the print name is empty.
    /// </summary>
    internal static void MakeJunctionTo(string link, string target)
    {
        Directory.CreateDirectory(link);
        byte[] name = Encoding.Unicode.GetBytes(target);
        byte[] data = new byte[8 + name.Length + 2 + 2];
        BitConverter.TryWriteBytes(data.AsSpan(2), (ushort)name.Length);
        BitConverter.TryWriteBytes(data.AsSpan(4), (ushort)(name.Length + 2));
        name.CopyTo(data, 8);
        Set(link, MountPoint, data);
    }

    /// <summary>The NT device that the drive <paramref name="drive"/>, such as <c>C:</c>, names: <c>\Device\HarddiskVolume3</c>.</summary>
    internal static string DeviceOf(string drive)
    {
        char[] target = new char[1024];
        int length = QueryDosDevice(drive, target, target.Length);
        return length == 0 ? throw new Win32Exception() : new string(target, 0, length).Split('\0')[0];
    }

    /// <summary>
    /// Asserts that no client has connected to the pipe <paramref name="name"/>, whose server has one instance and waits
    /// for a client. A client that connected took that instance, even after it closed, so a new client would time out.
    /// </summary>
    internal static void AssertNoClientConnected(string name)
    {
        using var client = new NamedPipeClientStream(".", name, PipeDirection.InOut);
        var exception = Record.Exception(() => client.Connect(0));
        Assert.True(exception is null, $"the compiler connected to the pipe: a new client gets {exception?.Message}");
    }

    private static void Set(string path, uint tag, byte[] data)
    {
        using var handle = CreateFile(path, GenericWrite, ShareAll, IntPtr.Zero, OpenExisting, BackupSemantics | OpenReparsePoint, IntPtr.Zero);
        if (handle.IsInvalid)
        {
            throw new Win32Exception();
        }

        byte[] buffer = new byte[8 + data.Length];
        BitConverter.TryWriteBytes(buffer, tag);
        BitConverter.TryWriteBytes(buffer.AsSpan(4), (ushort)data.Length);
        data.CopyTo(buffer, 8);
        if (!DeviceIoControl(handle, SetReparsePoint, buffer, buffer.Length, IntPtr.Zero, 0, out _, IntPtr.Zero))
        {
            throw new Win32Exception();
        }
    }

    [DllImport("kernel32.dll", EntryPoint = "CreateFileW", ExactSpelling = true, SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern SafeFileHandle CreateFile(
        string name, uint access, uint share, IntPtr security, uint disposition, uint flags, IntPtr template);

    [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DeviceIoControl(
        SafeFileHandle device, uint code, byte[] input, int inputSize, IntPtr output, int outputSize, out int returned, IntPtr overlapped);

    [DllImport("kernel32.dll", EntryPoint = "QueryDosDeviceW", ExactSpelling = true, SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern int QueryDosDevice(string name, [Out] char[] target, int size);
}
