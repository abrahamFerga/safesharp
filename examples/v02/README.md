# The API of v0.2

The goal after v0.1 ([ADR-0035](../../docs/decisions/ADR-0035-apis-and-benchmarks.md)): a small server for HTTP/1.1, as ordinary C#. It is a test of the language. It is not ready for the internet: it has no TLS, no accounts and no protection against many slow clients, and it only listens on the own computer.

| Request | Answer |
| --- | --- |
| `GET /health` | `ok` |
| `POST /format` | The JSON of the body, formatted by the tool of [v01](../v01/README.md), or 400 with the place of the first error |
| `PUT /items/{0 to 999}` | Stores the formatted JSON, up to 1,024 UTF-16 units before formatting |
| `GET /items/{0 to 999}` | What was stored, or 404 |
| `POST /stop` | Ends the server after the connections that are open |

~~~text
dotnet build Api -c Release
printf '8080\n4\n' | dotnet ../../artifacts/v02/bin/Api/release/Api.dll     # the port, or 0 for a free one, and the number of threads
~~~

- A connection stays open for the next request, unless the client sends `Connection: close` or HTTP/1.0, or the request was wrong.
- Limits: 8 KB for the request line and headers together (431), 1 MB for the body (413), 5 seconds without a byte (408, or the end if no request had started). A body needs `Content-Length`; `Transfer-Encoding` is 501.
- Each thread serves one connection at a time, so there are never more than that many at once. The threads that wait for a connection notice `POST /stop` after at most 5 seconds.
- `Listener`, `Connection`, `Threads`, `Locked<T>`, `IWork<TShared>` and `IChange<T>` are in `SafeSharp.Core`. So far they are drafts for .NET only.

`ApiTests` in `tests/SafeSharp.IntegrationTests` has the requests and the expected answers. `tests/SafeSharp.Benchmarks/programs/Api.rs` has the same design in Rust. By hand on Linux, 31 requests got the same bytes from both; no test compares them yet.

## What SafeSharp rejects
2026-12-24, with interfaces as constraints (ADR-0034):

| What | Code | Comes with |
| --- | --- | --- |
| `using var listener = ...` and `using var connection = ...` | SS100 | WP-20, resources |
| `Listener` and `Connection` | SS206 | WP-21, sockets |
| `class Server : IWork<Listener>`, and structs with `IChange<State>` | SS100: the interface is not one of the program | WP-23, threads |
| `Threads.Run`, `Locked<T>` | SS206 | WP-23, threads |

Nothing else is missing. With classes and interfaces of the same shape in the program itself, SafeSharp accepts the whole program, about 1,500 lines with those of the JSON tool. (Those stand-ins do nothing, so this says nothing yet about the rules for `using`.) Two lines had to change for it: `connection.Read(ref _buffer, _end, _buffer.Length - _end, ...)` reads the array while it is borrowed (SS208), and `Encode(Body, ref bytes, Encode(head, ref bytes, 0))` borrows it twice (SS202). Both became two statements.
