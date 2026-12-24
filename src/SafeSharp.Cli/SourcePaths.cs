namespace SafeSharp.Cli;

/// <summary>Which files the paths of a command line name, see ADR-0032.</summary>
internal static class SourcePaths
{
    /// <summary>
    /// Every file is itself. A folder stands for the files that <c>dotnet build</c> compiles for a project in it with default
    /// settings: all *.cs files in it and below, except in <c>bin</c> and <c>obj</c> directly in it and in folders whose name starts
    /// with a dot. Like MSBuild, this ignores the case of these names on every host.
    /// </summary>
    /// <exception cref="UsageException">Two paths name the same file.</exception>
    /// <exception cref="IOException">A folder has no source file, cannot be read or has a link to a folder in it.</exception>
    public static IReadOnlyList<string> Expand(IEnumerable<string> paths)
    {
        var files = new List<string>();
        var known = new HashSet<string>(OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
        foreach (string path in paths)
        {
            foreach (string file in Directory.Exists(path) ? FilesOf(path) : [path])
            {
                files.Add(known.Add(Path.GetFullPath(file)) ? file : throw new UsageException($"the source file '{file}' was specified more than once"));
            }
        }

        return files;
    }

    private static IEnumerable<string> FilesOf(string folder)
    {
        var found = new List<string>();
        var pending = new Stack<string>([""]);
        while (pending.TryPop(out string? below))
        {
            // Everything, with hidden files and without skipping what cannot be read.
            foreach (var entry in new DirectoryInfo(Path.Join(folder, below)).EnumerateFileSystemInfos("*", new EnumerationOptions { AttributesToSkip = 0, IgnoreInaccessible = false }))
            {
                string relative = below + entry.Name;
                if (entry is FileInfo)
                {
                    if (entry.Name.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
                    {
                        found.Add(relative);
                    }

                    continue;
                }

                if (entry.Name.StartsWith('.') || (below.Length == 0 && (IsNamed(entry, "bin") || IsNamed(entry, "obj"))))
                {
                    continue;
                }

                if (entry.LinkTarget is not null)
                {
                    throw new IOException($"the folder '{Path.Join(folder, relative)}' is a link; name its files or the folder itself");
                }

                pending.Push(relative + '/');
            }
        }

        return found.Count == 0
            ? throw new IOException($"the folder '{folder}' has no source file")
            : found.Select(f => Path.Join(folder, f.Replace('/', Path.DirectorySeparatorChar)));
    }

    private static bool IsNamed(FileSystemInfo entry, string name) => entry.Name.Equals(name, StringComparison.OrdinalIgnoreCase);
}
