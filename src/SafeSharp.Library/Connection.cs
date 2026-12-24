using System;
using SafeSharp.Library;

namespace SafeSharp;

/// <inheritdoc cref="Listener"/>
public sealed class Connection : IDisposable
{
    private readonly long _handle;

    internal Connection(long handle)
    {
        _handle = handle;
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
            error = SocketErrors.Of(-received);
            return 0;
        }

        return received;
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
                error = written < 0 ? SocketErrors.Of(-written) : IoError.Other;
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
