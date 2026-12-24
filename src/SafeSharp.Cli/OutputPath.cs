namespace SafeSharp.Cli;

/// <summary>
/// What the output path may name (ADR-0015, "Invariants"). Publishing writes the output to a temporary file next to the
/// path and renames it over the path. On Linux that rename replaces a file of any type except a directory, so a FIFO,
/// a socket or a device would become a regular file. So the path must name a regular file or nothing, and on Linux,
/// where a rename also replaces an open file, it must not name a source. <see cref="Check"/> says what each
/// host did.
/// </summary>
internal static class OutputPath
{
    private static readonly char[] Separators = ['\\', '/'];

    /// <summary>
    /// Refuses an output path that the rename must not replace. <see cref="CliApplication.Publish"/> calls this before the
    /// output is produced and again just before the rename; a change of the path after the second call is not detected.
    /// <list type="bullet">
    /// <item>On Linux, a path whose existing file is one of the sources (step 7). <c>stat</c> of the path, which follows every
    /// symbolic link in it, gives the device and inode of the open source, or of the file that the source's path names
    /// now, which an editor may have saved by rename meanwhile. A symbolic link to the source's folder, a symbolic link to
    /// the source and a hard link are refused. On Windows the open source protects itself: it is open without write or
    /// delete sharing.</item>
    /// <item>On both hosts, a path whose existing file is not a regular file: a directory, a device, a FIFO or named pipe,
    /// a socket. On Linux the rename replaced such a file with a regular file, except a directory, onto which it fails
    /// with EISDIR. On Windows, for a device or a named pipe, the command failed before the rename, when it created the
    /// temporary file, with a message about that file; on a folder the rename failed with "Access to the path is
    /// denied."; the file of a Unix domain socket and the files that WSL makes for a FIFO and for devices were replaced
    /// with a regular file, and the command exited with 0. On Linux, <c>stat</c> follows every symbolic link in the
    /// path, so a link to a device is refused.
    /// On Windows the path is judged by its spelling (<see cref="WindowsDevice"/>), then by its entry in its folder
    /// (<see cref="WindowsKind"/>), which is read without opening the file: the attributes of a link are its own, so a
    /// directory link or a junction counts as a folder, and the reparse tag tells the file of a Unix domain socket and the
    /// files that WSL makes for a FIFO and for devices. A file link at the end of the path is not followed; a rename
    /// replaces a name, so it should replace the link and not its target, which ADR-0015 records as not tried. Writing
    /// into such a file in place is not supported.</item>
    /// </list>
    /// On hosts other than Windows and Linux x64, <see cref="FileIdentity"/> fails closed.
    /// </summary>
    /// <exception cref="IOException">The path is refused, or cannot be checked.</exception>
    public static void Check(string fullPath, IReadOnlyList<FileStream> sources)
    {
        if (OperatingSystem.IsWindows())
        {
            if ((WindowsDevice(fullPath) ?? WindowsEntry(fullPath)) is { } kind)
            {
                throw NotRegularFile(fullPath, kind);
            }

            return;
        }

        if (FileIdentity.StatusOfPath(fullPath) is not { } output)
        {
            return;
        }

        if (sources.Any(s => output.Identity == FileIdentity.OfHandle(s.SafeFileHandle) || output.Identity == FileIdentity.OfPath(s.Name)))
        {
            throw new IOException($"the output file '{fullPath}' is {(sources.Count == 1 ? "the source file" : "one of the source files")}");
        }

        if (output.Type != FileType.Regular)
        {
            throw NotRegularFile(fullPath, output.Type switch
            {
                FileType.Directory => "a directory",
                FileType.CharacterDevice => "a character device",
                FileType.BlockDevice => "a block device",
                FileType.Fifo => "a FIFO",
                FileType.Socket => "a socket",
                var other => $"a file of type 0x{(int)other:x4}",
            });
        }
    }

    /// <summary>
    /// What a full Windows path names, judged from its spelling alone: a device, a named pipe or a mailslot; or null for a
    /// path below a drive, a volume or a network share. Nothing is opened or queried: on Windows, even reading the
    /// attributes of a named pipe connects to it. <see cref="Path.GetFullPath(string)"/> has already turned NUL, CON, COM1
    /// and the other reserved names, also in a folder, into <c>\\.\NUL</c> and so on. A volume may be named by a drive,
    /// by <c>Volume{GUID}</c>, by the DOS device <c>HarddiskVolume3</c> or by the NT device
    /// <c>GLOBALROOT\Device\HarddiskVolume3</c>; any other path below GLOBALROOT is a device, also <c>Device\Mup</c>, which
    /// reaches network shares and with them IPC$. Only text, so it runs on any host.
    /// </summary>
    internal static string? WindowsDevice(string fullPath)
    {
        if (!IsDevicePath(fullPath))
        {
            // C:\..., or \\server\share\..., where the shares PIPE, IPC$ and MAILSLOT reach the pipes and mailslots of the server.
            return IsSeparator(fullPath, 0) && IsSeparator(fullPath, 1) ? Share(fullPath[2..]) : null;
        }

        // \\.\, \\?\ or \??\, then the name of a device in the object manager, then possibly a path below it.
        string rest = fullPath[4..];
        int end = rest.IndexOfAny(Separators);
        string device = end < 0 ? rest : rest[..end];
        if (end >= 0 && (IsDrive(device) || IsVolume(device)))
        {
            return null; // \\?\C:\ is the root folder of a drive; \\?\C: without the separator is the volume itself.
        }

        if (end >= 0 && device.Equals("UNC", StringComparison.OrdinalIgnoreCase))
        {
            return Share(rest[(end + 1)..]);
        }

        if (end >= 0 && device.Equals("GLOBALROOT", StringComparison.OrdinalIgnoreCase) && IsVolumeDevice(rest[(end + 1)..]))
        {
            return null; // \\?\GLOBALROOT\Device\HarddiskVolume3\ is the root folder of a volume, named by its NT device.
        }

        return Pipe(device) ?? "a device";
    }

    /// <summary>
    /// What the entry of a full Windows path in its folder names (<see cref="FileEntry.Of"/>), for a path that
    /// <see cref="WindowsDevice"/> did not refuse. A separator at the end is left out, so that <c>out\</c> is judged like
    /// <c>out</c>. A root has no entry in a folder: it is a directory if it exists, and it is no pipe, because the spelling
    /// has ruled out the pipes and the share IPC$.
    /// </summary>
    internal static string? WindowsEntry(string fullPath)
    {
        string path = Path.TrimEndingDirectorySeparator(fullPath);
        if (string.IsNullOrEmpty(Path.GetDirectoryName(path)))
        {
            return Directory.Exists(path) ? "a directory" : null;
        }

        return WindowsKind(FileEntry.Of(path));
    }

    /// <summary>
    /// What a folder entry names if a rename must not replace it: a directory, also a directory link or a junction, whose
    /// own attributes say so; the file of a Unix domain socket; the file that WSL makes for a FIFO, a character device or a
    /// block device. Null for no file, and for any other file: a regular file, a file link, the link of WSL, and the other
    /// reparse points, which mark regular files, such as those of OneDrive or of compression. Only data, so it runs on any
    /// host.
    /// </summary>
    internal static string? WindowsKind(FileEntry? entry) => entry switch
    {
        null => null,
        { IsDirectory: true } => "a directory",
        { ReparseTag: FileEntry.UnixSocket } => "a socket",
        { ReparseTag: FileEntry.LinuxFifo } => "a FIFO",
        { ReparseTag: FileEntry.LinuxCharacterDevice } => "a character device",
        { ReparseTag: FileEntry.LinuxBlockDevice } => "a block device",
        _ => null,
    };

    /// <summary>For a device or a FIFO, the message also names <c>-o -</c>: <c>/dev/stdout</c> is one of them (ADR-0029, 2.9).</summary>
    private static IOException NotRegularFile(string fullPath, string kind) =>
        new($"the output file '{fullPath}' is {kind}, not a regular file; -o must name a regular file or a path that does not exist"
            + (kind is "a directory" or "a socket" ? "" : "; emit-mir and emit-llvm write to standard output with '-o -'"));

    /// <summary>The spellings that .NET treats as device paths: <c>\\.\</c>, <c>\\?\</c> (either separator) and <c>\??\</c>.</summary>
    private static bool IsDevicePath(string path) =>
        path.Length >= 4
        && ((IsSeparator(path, 0) && IsSeparator(path, 1) && path[2] is '.' or '?' && IsSeparator(path, 3))
            || path.StartsWith(@"\??\", StringComparison.Ordinal));

    private static bool IsSeparator(string path, int index) => index < path.Length && path[index] is '\\' or '/';

    private static bool IsDrive(string device) => device.Length == 2 && char.IsAsciiLetter(device[0]) && device[1] == ':';

    private static bool IsVolume(string device) =>
        (device.StartsWith("Volume{", StringComparison.OrdinalIgnoreCase) && device.EndsWith('}')) || IsHarddiskVolume(device);

    /// <summary><c>Device\HarddiskVolume3\...</c>: the NT device of a volume, then a separator.</summary>
    private static bool IsVolumeDevice(string path)
    {
        string[] parts = path.Split(Separators);
        return parts.Length >= 3 && parts[0].Equals("Device", StringComparison.OrdinalIgnoreCase) && IsHarddiskVolume(parts[1]);
    }

    /// <summary><c>HarddiskVolume</c> and a number, the name of a volume of a disk; not <c>HarddiskVolumeShadowCopy1</c>.</summary>
    private static bool IsHarddiskVolume(string name)
    {
        const string prefix = "HarddiskVolume";
        return name.Length > prefix.Length
            && name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
            && name.AsSpan(prefix.Length).IndexOfAnyExceptInRange('0', '9') < 0;
    }

    /// <summary>
    /// The pipes or mailslots of <c>server\share\...</c>, or null for any other share. PIPE and MAILSLOT are the Win32
    /// spelling of a server's pipes and mailslots; IPC$ is the share through which SMB serves its named pipes.
    /// </summary>
    private static string? Share(string serverAndShare)
    {
        string[] parts = serverAndShare.Split(Separators);
        return parts.Length < 2 ? null
            : parts[1].Equals("IPC$", StringComparison.OrdinalIgnoreCase) ? "a named pipe"
            : Pipe(parts[1]);
    }

    private static string? Pipe(string name) =>
        name.Equals("PIPE", StringComparison.OrdinalIgnoreCase) ? "a named pipe"
        : name.Equals("MAILSLOT", StringComparison.OrdinalIgnoreCase) ? "a mailslot"
        : null;
}
