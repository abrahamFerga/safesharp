using System;
using System.Net;
using System.Net.Sockets;

namespace SafeSharp;

/// <summary>Waits for connections of other programs on the same computer.</summary>
public sealed class Listener : IDisposable
{
    private readonly Socket _socket;
    private readonly int _timeout;

    private Listener(Socket socket, int timeout)
    {
        _socket = socket;
        _timeout = timeout;
    }

    public int Port => ((IPEndPoint)_socket.LocalEndPoint!).Port;

    /// <param name="port">0 for any that is free.</param>
    /// <param name="timeout">How many milliseconds its connections, and it itself, wait for the other side. At least 1.</param>
    public static Listener? Open(int port, int timeout, out IoError error)
    {
        var address = new IPEndPoint(IPAddress.Loopback, port); // Checks the port.
        ArgumentOutOfRangeException.ThrowIfLessThan(timeout, 1);
        var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        try
        {
            socket.Blocking = false; // Another thread can take a connection between Poll and Accept.
            socket.Bind(address);
            socket.Listen();
            error = IoError.None;
            return new Listener(socket, timeout);
        }
        catch (SocketException exception)
        {
            socket.Dispose();
            error = SocketErrors.From(exception);
            return null;
        }
    }

    /// <summary>The next connection, or null with <see cref="IoError.TimedOut"/> if there was none in time.</summary>
    public Connection? Accept(out IoError error)
    {
        try
        {
            Socket? socket = null;
            while (socket is null)
            {
                if (!_socket.Poll(TimeSpan.FromMilliseconds(_timeout), SelectMode.SelectRead))
                {
                    error = IoError.TimedOut;
                    return null;
                }

                try
                {
                    socket = _socket.Accept();
                }
                catch (SocketException exception) when (exception.SocketErrorCode is SocketError.WouldBlock or SocketError.ConnectionReset or SocketError.ConnectionAborted)
                {
                }
            }

            socket.Blocking = true;
            socket.NoDelay = true;
            socket.ReceiveTimeout = _timeout;
            socket.SendTimeout = _timeout;
            error = IoError.None;
            return new Connection(socket);
        }
        catch (SocketException exception)
        {
            error = SocketErrors.From(exception);
            return null;
        }
    }

    public void Dispose() => _socket.Dispose();
}

/// <summary>A connection with another program.</summary>
public sealed class Connection : IDisposable
{
    private readonly Socket _socket;

    internal Connection(Socket socket) => _socket = socket;

    /// <summary>Waits for at least one byte. Returns how many there were, and 0 at the end or after an error.</summary>
    public int Read(ref byte[] buffer, int start, int count, out IoError error)
    {
        var part = buffer.AsSpan(start, count);
        try
        {
            error = IoError.None;
            return part.IsEmpty ? 0 : _socket.Receive(part);
        }
        catch (SocketException exception)
        {
            error = SocketErrors.From(exception);
            return 0;
        }
    }

    /// <summary>Returns whether the system took all bytes.</summary>
    public bool Write(in byte[] buffer, int start, int count, out IoError error)
    {
        try
        {
            for (var rest = buffer.AsSpan(start, count); !rest.IsEmpty; rest = rest[_socket.Send(rest)..])
            {
            }

            error = IoError.None;
            return true;
        }
        catch (SocketException exception)
        {
            error = SocketErrors.From(exception);
            return false;
        }
    }

    public void Dispose() => _socket.Dispose();
}

internal static class SocketErrors
{
    public static IoError From(SocketException exception) => exception.SocketErrorCode switch
    {
        SocketError.AddressAlreadyInUse => IoError.AlreadyInUse,
        SocketError.AccessDenied => IoError.AccessDenied,
        SocketError.TimedOut or SocketError.WouldBlock => IoError.TimedOut,
        SocketError.ConnectionReset or SocketError.ConnectionAborted or SocketError.Shutdown or SocketError.NotConnected => IoError.Disconnected,
        _ => IoError.Other,
    };
}
