# ADR-0037: Sockets

Status: accepted on 2026-12-24 under the authority that the owner delegated on 2026-12-16, in the terms of [ADR-0035](ADR-0035-apis-and-benchmarks.md), section 3. It is WP-21 in that ADR. Extends [ADR-0036](ADR-0036-resources-and-files.md). [ADR-0057](ADR-0057-connections.md) adds connections to other programs and other addresses.

## Decision
### 1. Two resources
~~~csharp
public sealed class Listener : IDisposable
{
    public static Listener? Open(int port, int timeout, out IoError error);          // Port 0: any that is free.
    public int Port { get; }
    public Connection? Accept(out IoError error);                                    // The next connection, or null.
}

public sealed class Connection : IDisposable
{
    public int Read(ref byte[] buffer, int start, int count, out IoError error);     // 0 at the end, or after an error
    public bool Write(in byte[] buffer, int start, int count, out IoError error);    // All of it, or false.
}
~~~

- TCP over IPv4, and only for programs on the same computer: the address is always 127.0.0.1. The API and its benchmark need no other, and a program that others could reach by accident would be worse than one that cannot be reached.
- **Everything waits for a limited time.** `timeout` is in milliseconds, from 1. `Accept`, `Read` and `Write` give `TimedOut` after it. There is no way to wait without end, so a silent client cannot hold up a program for ever.
- `Read` waits for at least one byte. `Write` returns when the system has all bytes; that does not say that the other side read them.
- Small answers are sent at once (`TCP_NODELAY`).
- A port outside of 0 to 65535, a `timeout` below 1, or a part outside of the array is an error of the program (`argument out of range`).
- `Accept`, `Read` and `Write` do not change their object for the compiler, so they work through `in`. The system allows several threads to use a listener at once (ADR-0038).
- A program cannot connect to another one yet. Neither the API nor the middle end needs it.

### 2. MIR and the runtime
- One new rvalue for operations of the system on numbers, with a `long` as the result: listen, local port, accept. A negative result is the negated code of the system. Reading and writing are the operations of ADR-0036.
- Linux: `read` and `write` also work for sockets. The time limits are options of the socket, `SO_RCVTIMEO` (which `accept` follows as well) and `SO_SNDTIMEO`, so waiting costs no further call. `write` then gives the number of bytes that the system took in time, so after a short count the runtime sends nothing with `MSG_DONTWAIT`: if that works, the time has passed. For a file it gives `ENOTSOCK`. One call takes at most 0x7ffff000 bytes, so the runtime asks for no more and the library writes the rest; the time limit then starts again. A signal can also end `write` early; the runtime has no handlers, so that only happens to a program that was stopped and continued meanwhile, and gives `TimedOut` too.
- Windows: sockets have functions of their own for reading, writing and closing. The lowest bit of a handle, which Windows keeps free, tells the runtime that it is a socket. `accept` has no limit there, so the program waits with `WSAPoll` first; the listener does not block, because another thread can take the connection in between.
- `ws2_32.lib` is linked into every Windows program. The linker only takes what a program uses.

### 3. Errors
Measured with .NET 11 on Linux, where its codes are those of the system. Those of Windows come from its documentation and the tests in CI.

| `IoError` | .NET (`SocketError`) | Linux | Windows |
| --- | --- | --- | --- |
| `AlreadyInUse` | `AddressAlreadyInUse` | `EADDRINUSE` | 10048 |
| `AccessDenied` | `AccessDenied` | `EACCES` | 10013 |
| `TimedOut` | `TimedOut`, `WouldBlock` | `EAGAIN`, `ETIMEDOUT` | 10060, 10035 |
| `Disconnected` | `ConnectionReset`, `ConnectionAborted`, `Shutdown`, `NotConnected` | `ECONNRESET`, `ECONNABORTED`, `EPIPE`, `ENOTCONN` | 10054, 10053, 10058, 10057 |
| `Other` | the rest | the rest | the rest |

- A connection that ended before the program accepted it is no error: `Accept` waits for the next one.
- A port that connections used shortly before can be opened again, as on .NET (`SO_REUSEADDR` on Linux).

## Known differences
- When exactly the other side sees an error after the program has closed the connection depends on the system and on the timing, on both targets.

## Alternatives
- **An event loop** (`epoll`, I/O completion ports). Needed for more connections than threads. It would bring callbacks or `async`, which ADR-0035, section 6, puts off.
- **The address as a parameter.** Easy to add when a program needs it.
- **No time limits, as in Rust without options.** One silent client per thread would then stop the API.
- **Poll before each read.** It doubles the calls of the system for a request.

## Invariants
- A native program and .NET give the same bytes and the same `IoError` for the same behavior of the other side, except for the differences above.
- No `Accept`, `Read` or `Write` waits longer than its limit, except that several threads that accept from one listener can start the limit again when another one was faster (always on .NET, natively only on Windows).

## Test coverage
Connections that end early, are reset, stay silent, send one byte at a time, or do not read; many bytes in both directions; a port in use and one opened again. The same client against .NET and native programs at -O0 and -O3.
