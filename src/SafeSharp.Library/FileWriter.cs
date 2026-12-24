using System;
using SafeSharp.Library;

namespace SafeSharp;

/// <inheritdoc cref="FileReader"/>
public sealed class FileWriter : IDisposable
{
    private readonly long _handle;

    private FileWriter(long handle)
    {
        _handle = handle;
    }

    public static FileWriter? Create(string path, out IoError error)
    {
        var name = Paths.ForSystem(path);
        if (name == null)
        {
            error = IoError.NotFound;
            return null;
        }

        long handle = Files.OpenFile(in name, true);
        if (handle < 0)
        {
            error = Paths.ErrorOf(-handle);
            return null;
        }

        error = IoError.None;
        return new FileWriter(handle);
    }

    public bool Write(in byte[] buffer, int start, int count, out IoError error)
    {
        if (start < 0 || count < 0 || start > buffer.Length - count)
        {
            Failure.ArgumentOutOfRange();
        }

        while (count > 0)
        {
            int written = Files.WriteFile(_handle, in buffer, start, count);
            if (written <= 0)
            {
                error = written < 0 ? Paths.ErrorOf(-written) : IoError.Other;
                return false;
            }

            start += written;
            count -= written;
        }

        error = IoError.None;
        return true;
    }

    public void Dispose() { }
}
