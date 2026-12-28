# ADR-0057: Connections to other programs, and listening on any address

Status: accepted under the owner's delegated authority of 2026-12-28. Package L15 of [the plan for v0.2](../plan-v0.2.md). Extends [ADR-0037](ADR-0037-sockets.md), which only let programs listen, and only on 127.0.0.1.

## Decision
### 1. Three members
~~~csharp
public sealed class Connection : IDisposable
{
    public static Connection? Open(string address, int port, int timeout, out IoError error);
    public bool FinishWriting(out IoError error);
    // Read and Write as before
}

public sealed class Listener : IDisposable
{
    public static Listener? Open(string address, int port, int timeout, out IoError error);
    // Open(port, timeout, out error) as before: 127.0.0.1
}
~~~

- Both ends of a connection have the same type and the same rules: only `using` closes it, and there is no other `Dispose`. Nothing about ownership is new.
- The `Socket` and `TcpClient` of .NET stay out, for the reasons of ADR-0037: they report errors as exceptions, `TcpClient.Connect` has no time limit, and a silent peer holds up a program for ever. SS206 for a member of `System.Net` names the types to use instead.
- `timeout` limits the call of `Open`, and then each `Read` and `Write`, as for the connections of a listener.
- `FinishWriting` is `shutdown(Shutdown::Write)` of Rust. Without it, a client cannot say "that was all" and still read the answer. The other two forms of `shutdown` add nothing to `using`. On Linux, it is also `true` if the connection has already ended: .NET ignores `ENOTCONN` there (measured), so the library does the same, and the next `Write` gives `Disconnected`. What Windows reports then has not been measured. Both targets take `WSAENOTCONN` for success there, any other error is reported, and a test compares them.
- The port of `Connection.Open` is from 1 to 65535. Another one, or a `timeout` below 1, ends the program (`argument out of range`), before anything looks at the address.
- Listening for other computers needs an address in the source: `"0.0.0.0"`, or one of this computer. The form without an address stays local, so nothing becomes reachable by accident.

### 2. An address is four numbers
- The text has four decimal numbers from 0 to 255 with points between them: no spaces, and no zero in front of a number. That is the rule of Rust. .NET also takes `127.1`, `1`, `0x7F.0.0.1`, and `010.0.0.1` as octal; such a text gives `InvalidAddress` on both targets.
- `SafeSharp.Core` and the library compile the same source for it (`Addresses.cs`), as for `Result<T, E>`, so the two cannot differ.
- `0.0.0.0` is `InvalidAddress` for `Connection.Open`. Linux takes it for this computer, and Windows refuses it.
- A text and not a type of its own, because addresses come from a user or a file. If programs need to compare or store them, a type can be added beside it.

**No names.** `Connection.Open("localhost", …)` gives `InvalidAddress`. `getaddrinfo` has no time limit, reads the configuration of the system, and gives several addresses to try in turn. That needs a decision of its own.

**No IPv6.** The computer that this was written on has none, not even `::1`, so nobody could have run it. It needs a second form of the address in the runtime, and the size of the one that `Port` asks for. The text `::1` is `InvalidAddress` until then.

**No TLS.** It would be a library of its own, with a trusted store of certificates. A program can talk to a proxy on the same computer that does it.

### 3. Errors
Four values are new, at the end of `IoError`, so the numbers of the others stay:

| `IoError` | .NET (`SocketError`) | Linux | Windows |
| --- | --- | --- | --- |
| `Refused` | `ConnectionRefused` | `ECONNREFUSED` | 10061 |
| `AccessDenied` (as before) | `AccessDenied` | also `EPERM`, from a firewall | |
| `Unreachable` | `NetworkDown`, `NetworkUnreachable`, `HostDown`, `HostUnreachable` | `ENETDOWN`, `ENETUNREACH`, `EHOSTDOWN`, `EHOSTUNREACH` | 10050, 10051, 10064, 10065 |
| `InvalidAddress` | | not from the system | not from the system |
| `AddressNotAvailable` | `AddressNotAvailable` | `EADDRNOTAVAIL` | 10049 |

`TimedOut` also stands for `EINPROGRESS` and `EALREADY`, which Linux gives when the time of `connect` has passed.

### 4. MIR and the runtime
- `MirSystemFunction` gets `Connect` (address, port, time limit) and `FinishWriting` (handle), and `Listen` gets the address as its first argument. All are numbers: the address is an `int` with its first number in the lowest byte, which is how the memory of `sockaddr_in` has it. Both have no places and no loans, so the analyses need no change. Both verifiers and both emitters know them; the format of the MIR file is the same, with two more values for a number that was there.
- Linux: `SO_SNDTIMEO` also limits `connect`, so there is no more than one call. After a signal, the same call waits on for the same connection.
- Windows: `connect` has no limit, so the socket does not block, `select` waits for "can write" or "has failed", and `SO_ERROR` says which error. `WSAPoll`, which `accept` uses, does not report a failed connection before Windows 10 version 2004. A connection without an error that cannot write either is an error, not a success.
- .NET: `ConnectAsync` with a `CancellationToken`, because `Connect` cannot be given up.

## Known differences
- **Windows tries a refused connection again** for about two seconds, on both targets. With a shorter `timeout` it is `TimedOut` there, and `Refused` on Linux.
- The end of the queue of a listener: Linux leaves a new client waiting, Windows refuses it.
- What ADR-0037 says about the moment at which a side sees that the other one has gone.

## Alternatives
- **`TcpClient` and `NetworkStream` with the names of .NET.** The same names with other behavior on errors would break the rule that observable C# behavior stays.
- **`Result<Connection, IoError>`.** Resources cannot be in results (ADR-0036).
- **A blocking `connect` without a limit.** Linux gives up after about two minutes, and Windows after 21 seconds.

## Invariants
- `Connection.Open` gives a connection or an error, never both or neither, and leaves no socket open after an error.
- It returns after its time, plus what the system needs to run the program again. Only a signal starts the limit again.

## Test coverage
- `connect_both_sides`: a server and its client on two threads of one program; echo in small parts, 3 MB in each direction, the end of one direction, a silent and a closed peer, 300 short connections. `connect_addresses`: 26 texts that are no address, a used port, and a port where nobody listens.
- `ConnectTests`: every error that Linux documents for `connect` and `shutdown`, as .NET understands it; too many open files; the longest time limit; the client of `examples/v02` against its server, as two programs; the time limit against a full queue, and a refused port; 400 connections and 400 refusals with at most 16 open files.
- Not automatic, because tests stay on loopback: `0.0.0.0`, `AddressNotAvailable` and `Unreachable` were compared with .NET once, in a network namespace without a way out. So was a program that is stopped and continued while it connects, natively only.
- The runtime of Windows runs the fixtures, the limits and the many connections on Linux, with a fake of its sockets that ends the program if an argument is wrong, and lets each call fail while connecting. The real one runs only in CI, through the fixtures and the client.
- Rejected: a second owner, `Dispose`, no `using`, no test for `null`, a field, threads that share a connection, `TcpClient` and `Dns`.
