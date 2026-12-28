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

    public static Connection? Open(string address, int port, int timeout, out IoError error)
    {
        if (port < 1 || port > 65535 || timeout < 1)
        {
            Failure.ArgumentOutOfRange();
        }

        // 0.0.0.0 means every address of this computer, and only for a listener. Linux would take it for 127.0.0.1, Windows for an error.
        if (!Addresses.TryParse(address, out int number) || number == 0)
        {
            error = IoError.InvalidAddress;
            return null;
        }

        long handle = Network.Connect(number, port, timeout);
        if (handle < 0)
        {
            error = SocketErrors.Of(-handle);
            return null;
        }

        error = IoError.None;
        return new Connection(handle);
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

    public bool FinishWriting(out IoError error)
    {
        long result = Network.FinishWriting(_handle);
        if (result == (Paths.IsWindows() ? -10057 : -107)) // Not connected any more. .NET for Linux ignores that, too.
        {
            result = 0;
        }

        error = result < 0 ? SocketErrors.Of(-result) : IoError.None;
        return result >= 0;
    }

    public void Dispose() { }
}
