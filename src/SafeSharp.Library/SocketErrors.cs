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
                case 10061: // WSAECONNREFUSED
                    return IoError.Refused;
                case 10050: // WSAENETDOWN
                case 10051: // WSAENETUNREACH
                case 10064: // WSAEHOSTDOWN
                case 10065: // WSAEHOSTUNREACH
                    return IoError.Unreachable;
                case 10049: // WSAEADDRNOTAVAIL
                    return IoError.AddressNotAvailable;
                default:
                    return IoError.Other;
            }
        }

        switch (code)
        {
            case 1: // EPERM: a firewall on this computer
            case 13: // EACCES
                return IoError.AccessDenied;
            case 98: // EADDRINUSE
                return IoError.AlreadyInUse;
            case 11: // EWOULDBLOCK
            case 110: // ETIMEDOUT
            case 114: // EALREADY, as the next
            case 115: // EINPROGRESS: connect gives it when its time has passed
                return IoError.TimedOut;
            case 32: // EPIPE
            case 103: // ECONNABORTED
            case 104: // ECONNRESET
            case 107: // ENOTCONN
                return IoError.Disconnected;
            case 111: // ECONNREFUSED
                return IoError.Refused;
            case 100: // ENETDOWN
            case 101: // ENETUNREACH
            case 112: // EHOSTDOWN
            case 113: // EHOSTUNREACH
                return IoError.Unreachable;
            case 99: // EADDRNOTAVAIL
                return IoError.AddressNotAvailable;
            default:
                return IoError.Other;
        }
    }
}
