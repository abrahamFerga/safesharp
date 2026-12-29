# A small API

The second large example ([ADR-0035](../../docs/decisions/ADR-0035-apis-and-benchmarks.md)): a small server for HTTP/1.1, as ordinary C#. It is a test of the language. It is not ready for the internet: it has no TLS, no accounts and no protection against many slow clients, and it only listens on the own computer.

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
- `Listener`, `Connection`, `Threads`, `Locked<T>`, `IWork<TShared>`, `IChange<T>` and `IAttempt<T>` are in `SafeSharp.Core`.

`ApiTests` in `tests/SafeSharp.IntegrationTests` has the requests and the expected answers, for .NET and for native programs at -O0 and -O3. `tests/SafeSharp.Benchmarks/programs/Api.rs` has the same design in Rust. By hand on Linux, 31 requests got the same bytes from both; no test compares them yet.

## Its client
`Client` reads an address, a port, and then a request on each line. All requests use one connection ([ADR-0057](../../docs/decisions/ADR-0057-connections.md)). It knows only answers with `Content-Length`.

~~~text
dotnet safesharp.dll build Client Api/Utf8.cs -o client
printf '127.0.0.1\n8080\nGET /health\nPUT /items/1 {"a": [1, 2]}\n' | ./client
~~~

## Natively
SafeSharp accepts the program unchanged, about 1,500 lines with those of the JSON tool:

~~~text
dotnet safesharp.dll build Api ../v01/JsonFormat/{JsonError,JsonValue,Lexer,Parser,Writer}.cs -o api
~~~

It needed files, sockets and threads (ADR-0036 to ADR-0038). Two lines had to change before that: `connection.Read(ref _buffer, _end, _buffer.Length - _end, ...)` reads the array while it is borrowed (SS208), and `Encode(Body, ref bytes, Encode(head, ref bytes, 0))` borrows it twice (SS202). Both became two statements.
