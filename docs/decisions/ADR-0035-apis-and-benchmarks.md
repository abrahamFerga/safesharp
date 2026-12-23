# ADR-0035: Programs that serve requests, and what they are measured against

Status: proposed on 2026-12-23, at the owner's request, and accepted by the owner the same day ("Accept this order"). Nothing in it is implemented. It changes the order of the work after v0.1 in direction 8 of [ADR-0029](ADR-0029-decisions-and-direction.md) and in the amendment of [ADR-0004](ADR-0004-self-hosting.md), which have a note. [docs/DIRECTION.md](../DIRECTION.md) still shows the old order until the next merge into `main`, because only the session that merges edits it. v0.1 does not change. What this ADR proposes for ADR-0036 to ADR-0038 is decided in those ADRs. Three agents that had not written it checked the first draft; what they found is worked in (see "Record").

## Context
The owner said on 2026-12-23: "Eventually we need to be able to create APIs with our language for real testing. We would like to run benchmarks against normal C#, AOT C# and Rust. In different things, like IO, Threads, Concurrency, APIs, etc".

An API here is a program that waits for requests over the network, answers them and keeps running. It tests what no example tests today: memory that must stay flat for hours, input that nobody controls, errors of the system that are normal, and many requests at once.

### What exists
- Console input and output, one character or value at a time, without a buffer (ADR-0011, WP-10).
- Collections of objects (ADR-0021). Strings created at run time, unions and `Result<T, E>` are designed (ADR-0027, ADR-0020, ADR-0028), and v0.1 has a tool that reads and writes JSON. That is a large part of what a request handler does.
- [docs/benchmarks.md](../benchmarks.md): four small programs against Rust and .NET, measured on 2026-12-16 with .NET 10. No Native AOT.

### What is missing
`safesharp check` on small programs, 2026-12-23, build of a2aa6ca on Windows:

| Program | Result |
| --- | --- |
| Reads and writes a `byte[]`, and passes it with `in` | accepted |
| `Connection? Accept(int n, out int error)` and `bool TryAccept(int n, out Connection? c)`, with a class of the program | accepted |
| `File.ReadAllBytes`, `Thread.Start`, `Thread.Join` | SS206 |
| `using var`, an interface, a class constraint, `lock`, `"GET"u8`, a `ref struct` | SS100 |

No document plans sockets, although docs/01 §6 names networking as a domain. Threads, `async` and foreign functions are outside v0.1. docs/02 asks for a model like `Send` and `Sync` of Rust before there are threads.

### Why ASP.NET Core is not the way
Its programs are made of lambdas, `async`, dependency injection, inheritance and reflection. SafeSharp has none of these, and docs/01 §6 says not to optimize for compatibility with it. SafeSharp gets a small server of its own. ASP.NET Core is what it is compared with.

## Decision
### 1. An API is the goal after v0.1
v0.1 has a flagship that decides what the language needs. So does the next version: one small API, written first as ordinary C# that runs on .NET, in `examples/v02/`.

| Request | What it exercises |
| --- | --- |
| `GET /health` | The server alone: a fixed answer |
| `POST /format` | The JSON tool of v0.1 on the body: strings, objects and memory, no state |
| `GET /items/{id}` | Reading state that all requests share |
| `PUT /items/{id}` | Changing it |

The items are in memory, for a fixed set of ids, so that the state does not grow. No database, files served, TLS or accounts. What SafeSharp rejects in this program is the list of what is missing.

### 2. The order after v0.1
| | Before this ADR | Now |
| --- | --- | --- |
| 1 | Kinds, and unions with owners (ADR-0030) | Interfaces (ADR-0034) |
| 2 | Interfaces as constraints (ADR-0034) | Files and resources, sockets, the API on one thread, threads, the API on several threads |
| 3 | The middle end in the subset | Kinds, and unions with owners. In the other lane, at the same time as 1 and 2, if two sessions work |
| 4 | Files, shared objects that nothing can change, and the rest of the backlog | The middle end in the subset, then the rest of the backlog |

- **Interfaces are needed first,** for two reasons. C# allows `using` on a class only if it implements `IDisposable` (section 4). And .NET's `Thread` takes a delegate, which SafeSharp does not have, so the code of a thread must be a method that is called through an interface (section 5). ADR-0034 must therefore also let a class implement `IDisposable`.
- **Unions with owners are not needed.** A method that opens a connection returns `Connection?` and gives its error through `out`. SafeSharp accepts that form today, and `using` accepts `null`. A `Result<Connection, IoError>` would hold a resource inside of another value, which section 4 avoids.
- **The middle end needs files too,** so that part of the work serves both.

### 3. The system is reached through few, small, trusted functions
- Files, sockets and threads are types of `SafeSharp.Core` (direction 5 of ADR-0029). Programs get no foreign functions and no P/Invoke.
- Below the types for files and sockets is one internal class with the primitives: open, read, write, close, listen, accept, connect. They take numbers and arrays of bytes with a range, and return a count or an error code.
- Each primitive has two bodies: .NET on the managed target, the runtime of Windows or Linux on the native one. ADR-0028 §6 says that only `Failure` differs between the targets. That becomes: `Failure`, these primitives, and the types for threads.
- Threads are not functions on numbers, see section 5.
- Everything else, also reading and writing HTTP, is ordinary source in the subset, checked like a program and compiled for both targets.
- An expected error of the system is a value (`IoError`), not a failure. ADR-0019 stays for the console.
- The error codes of Windows, Linux and .NET differ. `IoError` is a short list of cases that all three can give, and one for the rest. The ADR of each step measures the mapping before it writes it down.

### 4. A connection is closed where the source says so
This is the hardest question of the first step. Freeing an object has no effect that a program can see, so the native program can do it at the end of a scope while .NET does it whenever it wants. Closing a socket or a file is visible: the other side notices, and another program can open the file. If only the native program closed it at the end of the scope, the two targets would behave differently.

C# has the answer: `using`. Proposed for ADR-0036:
- A *resource* is a class that must be closed. Only `SafeSharp.Core` declares them at first.
- **The compiler never frees a resource that is still open.** Every place where it would insert a free is an error, unless `using` closed the object: the end of a variable, a value that is replaced, a result that nobody uses, a temporary object as in `Accept().Send(1)`. A rule about variables alone would miss most of these; `check` accepts all four for an ordinary class today.
- The MIR verifier can check this without the frontend: no `drop` of a resource.
- Generic code is checked once for every type, so it would not see that `T` is a resource. A resource is no type argument, except where ADR-0036 names the type.
- The end of the scope uses a `using` variable, so it cannot be moved before.
- To start with, fields, arrays, collections and unions cannot hold resources.
- After a failure (status 134) the system closes everything. That both targets then look the same from the other side is to be measured.

### 5. Threads
Under the rules of today, two threads could never reach the same object: each object has one owner, and fields hold no references. Counted handles to objects that change, as `Arc<Mutex<T>>` in Rust, are not planned (docs/DIRECTION.md). Proposed for ADR-0038, whose design needs an independent review before any code:
- **One call starts the threads, lends them what they share with `in`, and returns when all have ended,** as `std::thread::scope` in Rust. `in` already forbids every change behind it (SS209). No handle is counted, and no thread outlives what it uses. No thread can be forgotten, either: .NET would wait for it at the end of `Main`, and a native program would not.

~~~csharp
interface IWork<TShared> { void Run(int thread, in TShared shared); }

using var listener = new Listener(8080);
var server = new Server();                     // implements IWork<Listener>; its items are in a Locked<Items>
Threads.Run(16, in server, in listener);       // 16 times server.Run(i, in listener)
~~~

- This shape, with empty classes for the types of `SafeSharp.Core`, compiles with the official C# 15 compiler. SafeSharp rejects it today only for the interfaces, the class constraint and `using`. `Listener` is a type argument here, one of the exceptions of section 4.
- **What can change while it is shared** are a few trusted types of `SafeSharp.Core` that can be used through `in`: an object behind a lock, which lends its content while the lock is held; a queue, whose elements move from one thread to another; and the listener. They cannot be written in the subset, so they are new trusted code, with an implementation for each target.
- **More than files need:** an operation in MIR that starts threads with lent objects, and a wait and a wake-up, so that a thread can sleep on an empty queue. Taking a lock twice on one thread is a failure on both targets; .NET's `Monitor` alone would allow it and lend the content twice.
- **What may be shared or sent** is computed from the parts of a type, as the kinds of ADR-0030 are. For objects of a program the answer is nearly always yes, because an object owns everything that it refers to.
- **Strings need an atomic count.** Theirs is not atomic (ADR-0027). To copy a string when it is sent is not enough: `string n = item.Name;` under a lock counts, and `n` is released after the lock. Either the count is atomic in all programs, or only in programs with threads. ADR-0038 measures both.
- **The console** is shared as well. The position in the native input buffer is a global without a lock, and the output buffer of WP-10 will be another one. Each call of `Console` takes one lock for its whole text.
- **The heap:** a Linux program tells glibc to use one arena (ADR-0015, step 5). All threads would wait for it. This is measured again, and the checked heap of the tests must work with threads.
- **A failure on one thread ends the program,** as an unhandled exception does on .NET.
- **Deadlocks** are possible and are not a memory error. The compiler does not promise their absence. No atomic numbers, no `volatile` and no `lock` statement at first.

### 6. `async` is not planned
It is decided again when the API runs on several threads and the measurements with a thousand connections show what one thread for each costs. `async` turns a method into an object that can stop in the middle, with loans, owners and resources alive across the stop, and each analysis would have to know it. Threads give a server that can be measured without that.

### 7. The server
- HTTP/1.1 with a `Content-Length`. Limits for the request line, the headers and the body. Anything else gets an error status and the connection closes.
- It listens on the own computer (`127.0.0.1`) unless the program says otherwise. No TLS.
- **On one thread it serves one connection at a time.** A client that keeps its connection open holds up all others. So this step is measured with one connection only.
- **On several threads** each thread accepts and serves one connection at a time. The number of connections at once is the number of threads. Waiting for many connections on one thread (`poll`, `WSAPoll`) is a possible later step.
- **Each read has a time limit,** set on the socket; then the connection closes. Without it, as many silent clients as there are threads stop the server.
- **A failed check ends the whole server,** not one request: an index outside an array, `x!` on `null`. The same source behaves so on .NET, but ASP.NET Core answers with 500 and goes on. Code that handles requests must turn every wrong input into a value, and the parser gets tests with random and broken input.
- It is a test of the language. It is not ready for the internet, and the documents say so.

### 8. Benchmarks
**Who is compared.** Two questions, two groups. A table never mixes them without saying so.

| Question | Compared |
| --- | --- |
| What does the compiler make of the same program? | The same source with SafeSharp, .NET and Native AOT, and the same design in Rust with its standard library only |
| What would a programmer use instead? | For every area idiomatic C# on .NET and with Native AOT, and idiomatic Rust. For the API: ASP.NET Core minimal API, and axum or hyper on tokio |

**What is measured, and when it becomes possible.**

| Area | Programs | Measured | Possible after |
| --- | --- | --- | --- |
| Calculation, memory, startup | The four that exist, and collections of objects | Time per call, allocations, peak memory, size, start of the process | Now for .NET 11 and Rust on Windows; WP-06 for Native AOT |
| Text and console | The JSON tool of v0.1; copying standard input to output | Bytes per second, peak memory | WP-10, WP-17 |
| Files | One large file; many small ones; read, write | Bytes and files per second, with the files in the memory of the system | WP-20 |
| API, one connection | The four requests of section 1 | Requests per second, latency at fixed rates, memory, time from start to the first answer | WP-22 |
| Threads | A sum in parts; objects through a queue; a lock that all threads want; allocation on all threads | Speed with 1, 2, 4, 8 and 16 threads against one thread, latency of a handover | WP-23 |
| API, many connections | The same four | The same with 1, 16, 64 and 1,024 connections, also with most of them idle. One thread for each connection in SafeSharp and in Rust with its standard library | WP-24 |

The last row shows what one thread per connection costs. tokio and Kestrel are built for many connections and will probably win there. That is why the row is there.

**Rules,** in addition to docs/03 "Benchmarks" and the method of docs/benchmarks.md:
- Every answer is checked. A run with a wrong answer or an error does not count.
- Latency is reported as p50, p95, p99, p99.9 and the maximum, at the same rates for all servers, with at least 100,000 answers for each number. It counts from the time when a request should have been sent: a client that waits for a slow answer before it sends the next request hides the slow answers.
- A server that cannot keep up with a rate is reported as such, without percentiles. The highest rate of each server is a number of its own.
- The client is the same for all servers and runs on other cores than the server, not only on other logical processors. A run in which the client is the limit is discarded; a server that does nothing shows where that limit is.
- The number of cores and of worker threads is set for every server and stands in the table. Left alone, each library counts processors in its own way.
- .NET runs warmed up. Every .NET server is measured with the workstation GC and with the server GC, because the defaults differ: a plain program takes the first, ASP.NET Core the second. The first requests are reported separately. No server logs its requests.
- Memory is reported at its peak and after the load ends. A long run compares the memory after the first million requests with that after at least ten minutes and ten million.
- **Client and server run on one computer, without a network.** The numbers compare servers with each other. They do not say how many requests a server answers behind a network, and for a short fixed answer most of the time may be the system's.
- Windows and Linux are separate tables. The Linux table names its machine and says so if it is a virtual one; today the only local Linux is one. CI runs the benchmark programs to see that they work; its times are not used, because the machines are shared.
- Nothing else runs on the computer. Raw numbers are kept with the date, the versions and the commit.
- A result that is bad for SafeSharp is published like every other. No table claims more than its programs show.

### 9. Work packages
For docs/DIRECTION.md. The session that merges adds them there, with other numbers if these are taken.

| WP | What | Before it | Gate |
| --- | --- | --- | --- |
| WP-18 | **The benchmarks that are possible now:** everything measured again on .NET 11, a program with collections of objects, Native AOT as a fourth side, and the benchmark program on Linux (it runs on Windows only). v0.1 needs these measurements anyway (WP-17); this does them earlier. Changes tools only. | WP-06 for the part with Native AOT | docs/benchmarks.md with raw numbers from a quiet computer |
| WP-19 | **The API on .NET first:** `examples/v02/`, the managed side of the types of `SafeSharp.Core` that it needs, as a draft for ADR-0036 to ADR-0038, requests with expected answers, the Rust version, and the list of what SafeSharp rejects | WP-17, ADR-0034 | It runs on .NET; the list exists |
| WP-20 | **Resources and files:** ADR-0036 | WP-19 and interfaces in `main` | ADR accepted; every way to forget to close is rejected, also by the verifier with MIR written by hand; errors compared with .NET on both hosts; independent review |
| WP-21 | **Sockets:** ADR-0037 | WP-20 | The same, with connections that end early, are reset, stay silent or send one byte at a time |
| WP-22 | **The API on one thread** | WP-21 | The flagship gives the same bytes on .NET, with Native AOT and natively; broken requests; the long run without growing memory; the measurements |
| WP-23 | **Threads:** ADR-0038 | WP-20; the design reviewed first | rustc agrees with the verdicts about what can be sent and shared; stress tests on both hosts; the question of sanitizers (ADR-0029, 2.22) answered; independent review |
| WP-24 | **The API on several threads** | WP-22, WP-23 | As WP-22, with the measurements of many connections |

WP-18 does not wait for v0.1. The others do.

## Alternatives
- **Kinds and unions with owners first, as planned before,** and in the first draft of this ADR. `Result` could then hold an object. But nothing in files, sockets or threads needs it, and a result that holds a connection makes the rule about closing harder.
- **Counted handles for what threads share,** as `Arc` in Rust. More freedom: threads could live as long as they want. But an object that changes would then have several owners, which ADR-0005 rejects and docs/DIRECTION.md does not plan. A server needs only threads that live as long as the server.
- **Self-hosting first, as planned before.** A trial with one analysis exists; the file format for MIR is not designed. A compiler reads one input and ends. It would never test threads, sockets, long runs or errors of the system.
- **Foreign functions, and a server from an existing C library.** Less to write. But the memory of the library is outside every analysis, and the measurements would be those of the library.
- **Compile ASP.NET Core programs.** It would mean most of C# and .NET (docs/01 §6, ADR-0004).
- **`async` instead of threads.** Closer to what C# programmers write, and needed for thousands of connections. It needs the most new analysis, and it still needs threads to use more than one processor.
- **Close a connection when its owner ends, without `using`.** Shorter, and as in Rust. But the same source would leave it open on .NET (section 4).
- **Existing benchmark collections,** such as TechEmpower. They measure frameworks with databases and thousands of connections. Later, perhaps; first the numbers must be ones that we can explain.

## Consequences
- Self-hosting moves back by six work packages, WP-19 to WP-24, of which it needs the one with files itself. ADR-0029, direction 8, and the amendment of ADR-0004 have a note.
- The trusted part grows: seven primitives for files and sockets on two systems, the start of threads, the lock, the queue with its wait and wake-up, and the time limit. ADR-0019 shows how much care reading and writing alone needed. This is the main cost.
- Rules for resources and for what threads share are new in the analyses and in the verifier. Direction 10 of ADR-0029 holds for them: what safety depends on can be checked on MIR.
- Tests that compare output still work for a server, because the client decides the order of requests. With threads the order is open, so tests compare results that do not depend on it, and rustc judges the rules.
- Downloads: the Native AOT compiler package is approved (ADR-0029, 2.5), in the version of the pin; the laptop has only the older 10.0.12. By that wording these are not approved: `Microsoft.AspNetCore.App.Runtime`, which ASP.NET Core with Native AOT needs and which a Native AOT build probably also fetches for console programs unless a setting stops it, so the owner is asked before WP-06; tokio with axum or hyper, before WP-22; and a client that makes the load, if it is not our own.

## Invariants
- The same source closes a file or connection at the same point on both targets.
- While several threads can reach an object, nothing changes it, except inside of the trusted types that are made for it.
- No thread outlives the call that started it.
- No program can reach the system except through the primitives of `SafeSharp.Core`.
- A published number names its program, commit, versions, machine and settings, and can be measured again with one command.

## Test coverage
None yet; this ADR changes documents only. Each work package names its gate.

## Open questions
Answered by the owner on 2026-12-23:
1. Is an API more important than self-hosting after v0.1? Yes.
2. Interfaces and the API before unions with owners? Yes, with unions in the other lane when two sessions work.

For the owner:
- WP-18 is part of the evidence for v0.1. Do it as soon as WP-06 is done, instead of at the end? Recommended: yes. It was not in the question that the owner answered.

For the later ADRs:
- Whether handling requests needs parts of arrays without copying (`Span<T>`), or whether an array with a range is enough. Measured in WP-22.
- How a lock lends its content in valid C#: with `using`, or through an interface with one method.
- Whether `in` is the right promise for the object whose method the threads run: the interface must say that `Run` does not change it, which is the declared contract of ADR-0034.
- What a program can do when it has to stop: today a server ends only from outside.
- Whether reading the time is a primitive too. A limit for a whole request needs it; the limit for each read does not.

## Record
- 2026-12-23, first draft: three agents that had not written it checked it, read-only, one against the repository, one the technical design, one the benchmark method. They gave 24 findings. The main ones: threads could not have shared anything under the project's own rules (found twice); a string that is copied when it is sent is not safe under a lock; a rule about variables alone lets connections be freed while they are open; unions with owners, the first draft's first step, are not needed; and the state of the API grew without end, so that no run could show stable memory.
- The author confirmed with `safesharp check` (build of a2aa6ca): two objects cannot hold the same third one (SS200); a string read through `in` can be kept by the caller (accepted); an object whose result is unused, replaced or passed to generic code that ignores it is accepted. The shape of section 5 gives no error of the C# compiler, only SS100.
- 2026-12-23, acceptance: the question to the owner was "Do you accept this order, with the API before self-hosting and interfaces before unions, so that I mark the proposal as accepted and commit it on this branch?" The answer: "Accept this order".
- Not verified: everything about .NET, Windows, Linux and Rust that is not in the table of "What is missing" comes from documentation, from the files of the SDK, or from knowledge. Nothing was built, run or measured for this ADR.
