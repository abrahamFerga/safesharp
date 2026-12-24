using System;
using SafeSharp.Library;

namespace SafeSharp;

/// <summary>ADR-0036. Closing it is the statement of MIR at the end of <c>using</c>, which takes the first field.</summary>
public sealed class FileReader : IDisposable
{
    private readonly long _handle;

    private FileReader(long handle)
    {
        _handle = handle;
    }

    public static FileReader? Open(string path, out IoError error)
    {
        var name = Paths.ForSystem(path);
        if (name == null)
        {
            error = IoError.NotFound;
            return null;
        }

        long handle = Files.OpenFile(in name, false);
        if (handle < 0)
        {
            error = Paths.ErrorOf(-handle);
            return null;
        }

        error = IoError.None;
        return new FileReader(handle);
    }

    public int Read(ref byte[] buffer, int start, int count, out IoError error)
    {
        if (start < 0 || count < 0 || start > buffer.Length - count)
        {
            Failure.ArgumentOutOfRange();
        }

        error = IoError.None;
        if (count == 0)
        {
            return 0;
        }

        int received = Files.ReadFile(_handle, ref buffer, start, count);
        if (received < 0)
        {
            error = Paths.ErrorOf(-received);
            return 0;
        }

        return received;
    }

    public void Dispose() { }
}
