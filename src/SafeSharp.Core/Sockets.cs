using System;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using SafeSharp.Library;

namespace SafeSharp;

/// <summary>Waits for connections of other programs.</summary>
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

    /// <summary>For programs on the same computer only.</summary>
    /// <inheritdoc cref="Open(string, int, int, out IoError)"/>
    public static Listener? Open(int port, int timeout, out IoError error) => Open("127.0.0.1", port, timeout, out error);

    /// <param name="address">An IPv4 address of this computer. With "0.0.0.0", every program that reaches the computer can connect.</param>
    /// <param name="port">0 for any that is free.</param>
    /// <param name="timeout">How many milliseconds its connections, and it itself, wait for the other side. At least 1.</param>
    public static Listener? Open(string address, int port, int timeout, out IoError error)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(port);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(port, IPEndPoint.MaxPort);
        ArgumentOutOfRangeException.ThrowIfLessThan(timeout, 1);
        if (!Addresses.TryParse(address, out int number))
        {
            error = IoError.InvalidAddress;
            return null;
        }

        Socket? socket = null;
        try
        {
            socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp); // Fails if too many files are open.
            socket.Blocking = false; // Another thread can take a connection between Poll and Accept.
            socket.Bind(new IPEndPoint(new IPAddress((uint)number), port));
            socket.Listen();
            error = IoError.None;
            return new Listener(socket, timeout);
        }
        catch (SocketException exception)
        {
            socket?.Dispose();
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
                if (!WaitForClient())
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

    /// <summary>Poll takes at most as many microseconds as an int has, which is less than the longest time limit.</summary>
    private bool WaitForClient()
    {
        const int Longest = 2_000_000;
        int rest = _timeout;
        while (rest > Longest)
        {
            if (_socket.Poll(TimeSpan.FromMilliseconds(Longest), SelectMode.SelectRead))
            {
                return true;
            }

            rest -= Longest;
        }

        return _socket.Poll(TimeSpan.FromMilliseconds(rest), SelectMode.SelectRead);
    }
}

/// <summary>A connection with another program.</summary>
public sealed class Connection : IDisposable
{
    private readonly Socket _socket;

    internal Connection(Socket socket) => _socket = socket;

    /// <summary>Connects to a program that listens.</summary>
    /// <param name="address">An IPv4 address, such as "127.0.0.1". Names are not looked up.</param>
    /// <param name="port">From 1.</param>
    /// <param name="timeout">How many milliseconds this call, and each of the others, waits for the other side. At least 1.</param>
    public static Connection? Open(string address, int port, int timeout, out IoError error)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(port, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(port, IPEndPoint.MaxPort);
        ArgumentOutOfRangeException.ThrowIfLessThan(timeout, 1);
        if (!Addresses.TryParse(address, out int number) || number == 0)
        {
            error = IoError.InvalidAddress;
            return null;
        }

        Socket? socket = null;
        try
        {
            socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp); // Fails if too many files are open.
            // Only the asynchronous Connect can be given up.
            using (var limit = new CancellationTokenSource(timeout))
            {
                socket.ConnectAsync(new IPEndPoint(new IPAddress((uint)number), port), limit.Token).AsTask().GetAwaiter().GetResult();
            }

            socket.NoDelay = true;
            socket.ReceiveTimeout = timeout;
            socket.SendTimeout = timeout;
            error = IoError.None;
            return new Connection(socket);
        }
        catch (SocketException exception)
        {
            error = SocketErrors.From(exception);
        }
        catch (OperationCanceledException)
        {
            error = IoError.TimedOut;
        }

        socket?.Dispose();
        return null;
    }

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

    /// <summary>Tells the other side that nothing more comes: its next <see cref="Read"/> after all bytes gives 0. This side can still read.</summary>
    /// <returns>On Linux, also true if the connection has already ended.</returns>
    public bool FinishWriting(out IoError error)
    {
        try
        {
            _socket.Shutdown(SocketShutdown.Send);
            error = IoError.None;
            return true;
        }
        catch (SocketException exception) when (exception.SocketErrorCode == SocketError.NotConnected)
        {
            error = IoError.None; // .NET for Linux ignores it already.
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
        SocketError.ConnectionRefused => IoError.Refused,
        SocketError.NetworkDown or SocketError.NetworkUnreachable or SocketError.HostDown or SocketError.HostUnreachable => IoError.Unreachable,
        SocketError.AddressNotAvailable => IoError.AddressNotAvailable,
        _ => IoError.Other,
    };
}
