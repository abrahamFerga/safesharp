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
}
