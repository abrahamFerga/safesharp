using System;
using SafeSharp.Library;

namespace SafeSharp;

/// <summary>ADR-0037. For the first field, see <see cref="FileReader"/>.</summary>
public sealed class Listener : IDisposable
{
    private readonly long _handle;
    private readonly int _timeout;

    private Listener(long handle, int timeout)
    {
        _handle = handle;
        _timeout = timeout;
    }

    public int Port => (int)Network.LocalPort(_handle);

    public static Listener? Open(int port, int timeout, out IoError error)
    {
        if (port < 0 || port > 65535 || timeout < 1)
        {
            Failure.ArgumentOutOfRange();
        }

        long handle = Network.Listen(port, timeout);
        if (handle < 0)
        {
            error = SocketErrors.Of(-handle);
            return null;
        }

        error = IoError.None;
        return new Listener(handle, timeout);
    }

    public Connection? Accept(out IoError error)
    {
        long handle = Network.Accept(_handle, _timeout);
        if (handle < 0)
        {
            error = SocketErrors.Of(-handle);
            return null;
        }

        error = IoError.None;
        return new Connection(handle);
    }

    public void Dispose() { }
}
