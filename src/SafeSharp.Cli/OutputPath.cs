namespace SafeSharp.Cli;

/// <summary>
/// What the output path may name (ADR-0015, "Invariants"). Publishing writes the output to a temporary file next to the
/// path and renames it over the path, and a rename replaces whatever the path names. So the path must name a regular file
/// or nothing, and on Linux, where a rename also replaces an open file, it must not name the source.
/// </summary>
internal static class OutputPath
{
    private static readonly char[] Separators = ['\\', '/'];

    /// <summary>
    /// Refuses an output path that the rename must not replace. <see cref="CliApplication.Publish"/> calls this before the
    /// output is produced and again just before the rename; a change of the path after the second call is not detected.
    /// <list type="bullet">
    /// <item>On Linux, a path whose existing file is the source (step 7). <c>stat</c> of the path, which follows every
    /// symbolic link in it, gives the device and inode of the open source, or of the file that the source's path names
    /// now, which an editor may have saved by rename meanwhile. A symbolic link to the source's folder, a symbolic link to
    /// the source and a hard link are refused. On Windows the open source protects itself: it is open without write or
    /// delete sharing.</item>
    /// <item>On both hosts, a path whose existing file is not a regular file: a directory, a device, a FIFO or named pipe,
    /// a socket. On Linux the rename replaced such a file with a regular file; on Windows it failed with a message about
    /// the temporary file. On Linux, <c>stat</c> follows every symbolic link in the path, so a link to a device is refused.
    /// On Windows the path is judged by its spelling (<see cref="WindowsDevice"/>), by
    /// <see cref="Directory.Exists(string?)"/>, which reads the attributes of a symbolic link itself, so a directory link
    /// or a junction counts as a folder, and by the reparse tag of the file (<see cref="ReparseTag"/>), which tells the
    /// file of a Unix domain socket; other reparse points, such as the files of OneDrive, are files. A file link at the
    /// end of the path is not followed; a rename replaces a name, so it should replace the link and not its target, which
    /// ADR-0015 records as not tried. Writing into such a file in place is not supported.</item>
    /// </list>
    /// On hosts other than Windows and Linux x64, <see cref="FileIdentity"/> fails closed.
    /// </summary>
    /// <exception cref="IOException">The path is refused, or cannot be checked.</exception>
    public static void Check(string fullPath, FileStream source)
    {
        if (OperatingSystem.IsWindows())
        {
            string? kind = WindowsDevice(fullPath)
                ?? (Directory.Exists(fullPath) ? "a directory" : null)
                ?? (ReparseTag.Of(fullPath) == ReparseTag.UnixSocket ? "a socket" : null);
            if (kind is not null)
            {
                throw NotRegularFile(fullPath, kind);
            }

            return;
        }

        if (FileIdentity.StatusOfPath(fullPath) is not { } output)
        {
            return;
        }

        if (output.Identity == FileIdentity.OfHandle(source.SafeFileHandle) || output.Identity == FileIdentity.OfPath(source.Name))
        {
            throw new IOException($"the output file '{fullPath}' is the source file");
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
    /// and the other reserved names, also in a folder, into <c>\\.\NUL</c> and so on. Only text, so it runs on any host.
    /// </summary>
    internal static string? WindowsDevice(string fullPath)
    {
        if (!IsDevicePath(fullPath))
        {
            // C:\..., or \\server\share\..., where the shares PIPE and MAILSLOT reach the pipes and mailslots of the server.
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

        return Pipe(device) ?? "a device";
    }

    private static IOException NotRegularFile(string fullPath, string kind) =>
        new($"the output file '{fullPath}' is {kind}, not a regular file; -o must name a regular file or a path that does not exist");

    /// <summary>The spellings that .NET treats as device paths: <c>\\.\</c>, <c>\\?\</c> (either separator) and <c>\??\</c>.</summary>
    private static bool IsDevicePath(string path) =>
        path.Length >= 4
        && ((IsSeparator(path, 0) && IsSeparator(path, 1) && path[2] is '.' or '?' && IsSeparator(path, 3))
            || path.StartsWith(@"\??\", StringComparison.Ordinal));

    private static bool IsSeparator(string path, int index) => index < path.Length && path[index] is '\\' or '/';

    private static bool IsDrive(string device) => device.Length == 2 && char.IsAsciiLetter(device[0]) && device[1] == ':';

    private static bool IsVolume(string device) =>
        device.StartsWith("Volume{", StringComparison.OrdinalIgnoreCase) && device.EndsWith('}');

    /// <summary>The pipes or mailslots of <c>server\share\...</c>, or null for any other share.</summary>
    private static string? Share(string serverAndShare)
    {
        string[] parts = serverAndShare.Split(Separators);
        return parts.Length >= 2 ? Pipe(parts[1]) : null;
    }

    private static string? Pipe(string name) =>
        name.Equals("PIPE", StringComparison.OrdinalIgnoreCase) ? "a named pipe"
        : name.Equals("MAILSLOT", StringComparison.OrdinalIgnoreCase) ? "a mailslot"
        : null;
}
