namespace SafeSharp.Library;

internal static class SocketErrors
{
    /// <summary>What an error code of the system means for a socket. Some mean something else for a file.</summary>
    public static IoError Of(long code)
    {
        if (Paths.IsWindows())
        {
            switch (code)
            {
                case 10013: // WSAEACCES
                    return IoError.AccessDenied;
                case 10048: // WSAEADDRINUSE
                    return IoError.AlreadyInUse;
                case 10035: // WSAEWOULDBLOCK
                case 10060: // WSAETIMEDOUT
                    return IoError.TimedOut;
                case 10053: // WSAECONNABORTED
                case 10054: // WSAECONNRESET
                case 10057: // WSAENOTCONN
                case 10058: // WSAESHUTDOWN
                    return IoError.Disconnected;
                default:
                    return IoError.Other;
            }
        }

        switch (code)
        {
            case 13: // EACCES
                return IoError.AccessDenied;
            case 98: // EADDRINUSE
                return IoError.AlreadyInUse;
            case 11: // EWOULDBLOCK
            case 110: // ETIMEDOUT
                return IoError.TimedOut;
            case 32: // EPIPE
            case 103: // ECONNABORTED
            case 104: // ECONNRESET
            case 107: // ENOTCONN
                return IoError.Disconnected;
            default:
                return IoError.Other;
        }
    }
}
