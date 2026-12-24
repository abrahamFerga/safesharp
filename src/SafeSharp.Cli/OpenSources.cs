namespace SafeSharp.Cli;

/// <summary>
/// The source files, held open until the output is published. On Windows, without write or delete sharing, so that no spelling of
/// the output path (\\?\ prefix, short name, hard link) can replace one of them. Linux ignores open files when it renames; there
/// Publish compares the output with these files (<see cref="OutputPath.Check"/>).
/// </summary>
internal sealed class OpenSources : IDisposable
{
    private readonly List<FileStream> _files = [];

    public IReadOnlyList<FileStream> Files => _files;

    public byte[] Read(string path)
    {
        var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        _files.Add(file);
        byte[] content = new byte[file.Length];
        file.ReadExactly(content);
        return content;
    }

    public void Dispose() => _files.ForEach(f => f.Dispose());
}
