namespace SafeSharp.Library;

/// <summary>
/// Sockets as the system knows them, see ADR-0037. The compiler replaces calls of these methods with functions of the runtime. A
/// negative result is the negated error code of the system. <see cref="Files"/> reads and writes connections, too.
/// </summary>
internal static class Network
{
    /// <param name="address">As <see cref="Addresses"/> has it.</param>
    public static long Listen(int address, int port, int timeout) => -1;

    public static long LocalPort(long listener) => -1;

    public static long Accept(long listener, int timeout) => -1;

    public static long Connect(int address, int port, int timeout) => -1;

    public static long FinishWriting(long connection) => -1;
}
