namespace SafeSharp;

/// <summary>Why the system did not do something with a file or connection.</summary>
public enum IoError
{
    None,
    NotFound,
    AccessDenied,
    AlreadyInUse,
    TimedOut,
    Disconnected,
    Other,

    /// <summary>The other computer is there, but no program accepts connections on this port.</summary>
    Refused,

    /// <summary>There is no way to the network or the computer.</summary>
    Unreachable,

    /// <summary>The text is no IPv4 address, or one that nobody can connect to.</summary>
    InvalidAddress,

    /// <summary>To listen: this computer does not have the address. To connect: usually that no port is free for one more connection.</summary>
    AddressNotAvailable,
}
