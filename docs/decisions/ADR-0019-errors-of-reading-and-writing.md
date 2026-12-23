# ADR-0019: Errors of reading and writing are failures

Status: accepted by the owner on 2026-12-21, as a plan. The part for Linux is implemented (2026-12-21, after step 5 of [ADR-0015](ADR-0015-linux-x64-target.md); see "Implementation on Linux"). The part for Windows was measured on Windows (see "Measurements on Windows"); on 2026-12-22 the owner chose that Windows programs do what .NET does there, also with a standard handle that .NET replaces with a null writer or reader. It is implemented (see "Implementation on Windows"); the owner's Windows session reported on 2026-12-22 that the suite passed on Windows, with every case of `WindowsRuntimeTests`. Both parts were merged into `main` on 2026-12-22, with step 5 of ADR-0015, at the owner's request. The number skips 0016 to 0018, which the branches of M7 and M8 used for three of their ADRs. In `main` those are ADR-0024 to ADR-0026 since 2026-12-22, and 0016 to 0018 are no longer used (docs/decisions/README.md).

## Context
ADR-0011 says that the native program ignores errors of the operating system, and that .NET also ignores most of them. Step 4 of ADR-0015 kept that rule on Linux. Its independent review showed that .NET does not ignore them:
- In the sources of .NET 10.0.0, `ConsolePal.Unix.cs` returns silently from a write only on `EPIPE`, waits on `EAGAIN` and throws an `IOException` for every other error. Reading throws for every error. `ConsolePal.Windows.cs` ignores `ERROR_NO_DATA`, `ERROR_BROKEN_PIPE` and `ERROR_PIPE_NOT_CONNECTED` when writing, treats `ERROR_NO_DATA` and `ERROR_BROKEN_PIPE` as the end of the input when reading, and throws for every other error.
- Measured on the Linux VM with .NET 10.0.12 and the native program at O0 and O3: standard output `/dev/full` or closed, a single injected `EIO`, standard input that is a directory, and an empty non-blocking input. .NET ended with an `IOException` and status 134 each time. The native program went on: it lost output, or read -1 and then read data again.

A program that goes on after such an error writes other bytes than .NET, and does not fail as ADR-0007 says. That breaks the invariant of ADR-0015: "On each host, a native program writes the same bytes as .NET on that host, or fails as ADR-0007 says". It also computes with input that it did not get.

## Decision
An error of the system when reading or writing is a failure as in ADR-0007: a message on standard error and status 134. A closed pipe is not an error, as in .NET.

| Case | Native program |
| --- | --- |
| Writing to a closed pipe: `EPIPE` on Linux; `ERROR_NO_DATA`, `ERROR_BROKEN_PIPE` or `ERROR_PIPE_NOT_CONNECTED` on Windows | Ignored, as now. Later writes are tried again and ignored the same way. |
| Every other error of writing, also a `write` that writes nothing and a `poll` that fails other than with `EINTR`; on Windows also a `_write` that writes fewer bytes than asked (2026-12-22, see "Deviation from .NET") | `safesharp: cannot write the output`, status 134 |
| Reading from a closed pipe on Windows: `_read` returns 0, or fails with `ERROR_NO_DATA` or `ERROR_BROKEN_PIPE` | The end of the input, as now |
| Windows: no standard output handle (0 or `INVALID_HANDLE_VALUE`), or one that refuses a `WriteFile` of zero bytes, checked before the first write | All output is dropped, without a message, as .NET's `TextWriter.Null` (decided on 2026-12-22) |
| Windows: no standard input handle (0 or `INVALID_HANDLE_VALUE`) | The end of the input, as .NET's `Stream.Null` (decided on 2026-12-22) |
| Every other error of reading, also `EAGAIN` | `safesharp: cannot read the input`, status 134 |
| `EINTR` on Linux | Repeated, as now |
| `EAGAIN` when writing on Linux | Waits with `poll` and writes again, as now |
| An error while writing the message of a failure | Ignored; the program still ends with 134. Nothing could report it. |

- The bytes written before the failing call stay written. .NET writes them as well, because `Console.Out` flushes after every call, and neither side has a buffer of its own.
- The two messages join the list of ADR-0007 and `docs/diagnostics.md`. On .NET the same programs end with an unhandled `IOException`; the tests compare that, as they compare other failures.
- The runtime changes on both targets, in the functions for writing, reading and failing only. On Linux they are in `LlvmRuntime.Linux.cs`. On Windows `write_bytes` and `read_input` change in `LlvmRuntime.cs`, which branches for M7 and M8 also change, and the rest is in `LlvmRuntime.Windows.cs`.

## Implementation on Linux (2026-12-21)
On the branch `claude/beautiful-clarke-cxjkqk`, after the commit of step 5 of ADR-0015, at the request of the owner, relayed by another Claude session. Only `LlvmRuntime.Linux.cs` changes. The Windows module of every accepted source in `tests/fixtures` and `examples` is identical byte for byte to that of step 5 (297 modules; 356 sources are rejected before emission, as before).

### What exists
- `safesharp_write_all` returns `i1`: true when every byte is written, and also after `EPIPE`, false after any other error. `EINTR` repeats the call, `EAGAIN` waits in `poll` and writes again, as before. A `write` that returns 0 and a `poll` that fails other than with `EINTR` return false.
- `safesharp_write_bytes` writes to standard output and calls `safesharp_fail_cannot_write` when `write_all` returns false: `safesharp: cannot write the output`, 134.
- `safesharp_fail` ignores the result of `write_all` on standard error and ends with 134 in every case.
- `safesharp_read_input` repeats after `EINTR`, and calls `safesharp_fail_cannot_read` after every other error, also `EAGAIN`: `safesharp: cannot read the input`, 134. A `read` of 0 is the end of the input, as before.
- `EPIPE` is 32, checked against the headers of glibc like the other constants. No declaration changes, so the imports of the executables are those of step 5.

### Deviations from the plan
- .NET does not always throw an `IOException`. Measured with .NET 10.0.12: for `EBADF`, a standard output or input opened in the wrong direction, it throws an `UnauthorizedAccessException` ("Access to the path is denied") whose inner exception is the `IOException`, and for an empty non-blocking input (`EAGAIN`) an `IOException` whose message is that of a sharing violation ("The process cannot access the file because it is being used by another process."). These cases still end with status 134 and an unhandled exception. "Context" above names only `IOException`; the tests name the exception of each case.
- .NET does not see a closed standard output or input. Its runtime opens pipes of its own when it starts, and the lowest free descriptor goes to one of them. With descriptor 1 closed, .NET writes to the read end of such a pipe and throws the `UnauthorizedAccessException` above; with descriptor 0 closed, .NET 10 waited forever to read from it. Found by the independent review and confirmed here: after 4 seconds .NET still waited, with descriptor 0 a pipe. Since the move to .NET 11 (ADR-0020), a program with descriptor 0 closed does not start at all: on 2026-12-23 on the cloud VM, .NET 11.0.1 wrote `Failed to create CoreCLR, HRESULT: 0x8007FF07` and exited with 137 (an exit, not SIGKILL), where .NET 10.0.12 ran the same program to its end. With descriptor 1 closed, both still throw the `UnauthorizedAccessException`. "Context" counted the closed output as a case of .NET throwing; that holds only by accident. The native program ends with its message and 134 in both cases, which ADR-0007 allows; the tests check only the native program there.
- The fakes of the tests end with status 99 when they fail themselves, instead of `abort`: the status of `abort` is 134, which these tests now expect from the program.

### Tests
- `LlvmEmitterTests.Linux_errors_of_writing_and_reading_are_failures` pins `safesharp_write_bytes`, `safesharp_fail` and `safesharp_wait_for_output` whole, each branch of `safesharp_write_all` and its advance after a partial write, the error path of `safesharp_read_input`, and both messages. On a Windows host it is the only check of these functions.
- `LinuxRuntimeTests.Errors_of_the_system_end_the_program_like_on_dotnet`, on the real system, 7 cases: a launcher in C makes standard output `/dev/full` (`ENOSPC`) or `/dev/null` opened only for reading (`EBADF`), or makes standard input `/` (`EISDIR`), `/dev/null` opened only for writing (`EBADF`), or a pipe that stays open and empty and is non-blocking (`EAGAIN`). .NET, and the native program at O0 and O3, write the same bytes before the error, also when the program wrote before it failed to read. .NET ends with 134 and the named exception; the native program ends with 134 and exactly its message. With standard output or input closed, only the native program runs, for the reason above. Writing into a closed pipe stays ignored (the tests of step 4).
- `LinuxRuntimeTests.The_runtime_handles_every_result_of_the_system`, on a fake system: 16 scenarios, 4 more than before. The ones that went on before now fail: `EIO` after 2 bytes writes those 2 bytes and then the message; a `write` of 0 after 2 bytes, a failed `poll`, `EAGAIN` and `EIO` when reading, and `EIO` when reading after a write. New: `EPIPE` followed by a second write, which is tried and written; `EIO` on the output and then on standard error, which ends with 134 and no message; and two reads of 0, which give -1 twice.
- The final tests were also run against the runtime of step 5: the unit test fails, and 14 of the 40 `LinuxRuntimeTests` fail, the 7 changed scenarios and all 7 cases of the real system. In the 5 cases with .NET, .NET passes its part; the native program ends with the program's own status, 7 or 5, and writes `-1` for the input it could not read.

### Independent review
A separate agent that had not written the code reviewed f871350 (the code of faa675e). No blockers.
- It found no path that loops without a call to the system, returns success after an error, or fails from inside `safesharp_fail`. With a real signal (a handler for `SIGUSR1` without `SA_RESTART`, sent to the program's thread), `read` and `write` were interrupted and repeated, with the right output and status at O0 and O3.
- Against .NET 10.0.12 at O0 and O3, the same status and the same bytes before the failure: the cases of the tests, a full standard output together with a closed or full standard error (134 without a message on both sides), `Console.Write("")` on an unusable output (no write, status 7 on both), reading after the end of the input, and a pipe whose reader closes while the native program waits in `poll`. A write error in the middle of a long output: under `RLIMIT_FSIZE` limits from 255 to 11,006 bytes, with `SIGXFSZ` ignored, the files that .NET and the native program wrote had the same size and MD5, and both ended with 134. .NET starts under that limit only with `DOTNET_EnableWriteXorExecute=0`; this is not in the suite. A broken pipe as standard error while standard output fails ends .NET with SIGABRT and the native program with 134, the known difference of ADR-0007.
- All 297 Linux modules pass the verifier and `llc` at O0 and O3, and differ from step 5 only in the changed functions. No `noalias`, `nsw`, `nuw`, `inbounds`, `nonnull`, `readonly` or alignment. The Windows modules of all 297 sources are identical to those of the parent commit.
- 20 mutations, all caught by `LinuxRuntimeTests`. Two survived the unit test, in code this change did not touch: `poll` giving up after `EINTR`, and a partial write counted as complete. The unit test now pins both, and fails for both mutations.
- Should-fix, all done: the closed standard input and output (above, now native-only rows), and stale documentation in this ADR, ADR-0007, ADR-0011, ADR-0015, `docs/diagnostics.md` (which also lacked the message of step 5) and STATUS.md. Not done (nits): a real-system row for a write that fails after part of the output (the fake system covers the bytes before a failure, and the review measured it); `poll` reporting `POLLERR` or `POLLHUP`, which the runtime does not read; and the unchanged output assertion of rows whose standard output is not a pipe.
- Not verified: Windows, reading from a terminal, `EINTR` in .NET, and a `poll` that keeps reporting ready while `write` keeps failing with `EAGAIN`.

## Measurements on Windows (reported, 2026-12-21)
Measured in the owner's Windows session by a helper agent, and reported to this session; this session did not observe them. Windows 11 Pro 10.0.26300 x64; cl 19.51.36257 with `/MT` (MSVC 14.51.36231, UCRT and SDK 10.0.26100.0, the toolchain that `NativeToolchain` picks there); .NET SDK 10.0.401 with runtime 10.0.12. A C program made SafeSharp's two `_setmode(…, _O_BINARY)` calls, then called `_write(1, "BBBB", 4)` twice or `_read(0, buf, 4096)`, and logged the result, `errno`, `_doserrno` and `GetLastError`. A .NET program used `Console.Write`, `Console.Out.Write` and `Flush`, and `Console.Read`, once catching exceptions and once not. The handles were set up by a C launcher (`CreateProcessW` with `STARTF_USESTDHANDLES`), by `System.Diagnostics.Process`, cmd and Git Bash, and inside the programs: 60 cases for each of 3 programs, run twice with the same results, except one .NET case that is not deterministic (below).

### The static C runtime
| Call | Situation | Result | `errno` | `_doserrno` |
| --- | --- | --- | --- | --- |
| `_write` | a pipe whose reader is gone: anonymous pipe, `prog \| exit 0` in cmd, `Process` with `StandardOutput.Close()`, a named pipe whose server closed it, also a write that was already blocked | -1 | `EINVAL` | 232 `ERROR_NO_DATA` |
| `_write` | a named pipe after `DisconnectNamedPipe`, also during a blocked write | -1 | `EINVAL` | 233 `ERROR_PIPE_NOT_CONNECTED` |
| `_write` | a file opened only for reading | -1 | `EBADF` | 5 |
| `_write` | no handle, `INVALID_HANDLE_VALUE`, a closed or dangling handle, `FreeConsole` | -1 | `EBADF` | 6 |
| `_read` | a pipe whose writer is gone, after its data or without data; a named pipe whose server closed it | 0 | unchanged | unchanged (`GetLastError` 109) |
| `_read` | a disconnected named pipe | -1 | `EINVAL` | 233 |
| `_read` | an empty non-blocking named pipe | -1 | `EINVAL` | 232 |
| `_read` | a file opened only for writing | -1 | `EBADF` | 5 |
| `_read` | no handle, `INVALID_HANDLE_VALUE`, a closed or dangling handle | -1 | `EBADF` | 6 |
| `_read` | `NUL`, an empty file | 0 | | (`GetLastError` 0) |

- `errno` cannot recognize a closed pipe: the UCRT maps 232 and 233 to its default, `EINVAL`. `_doserrno` or `GetLastError` can. Error 109 (`ERROR_BROKEN_PIPE`) never occurred on a write.
- A blocked write that fails reports no partial count. A second `_write` gave the same codes as the first. `_setmode` never failed, also on closed handles. At its start, the C runtime stores -2 for a standard handle that is null, `INVALID_HANDLE_VALUE` or of an unknown type.

### .NET 10.0.12 on Windows
It behaves as its sources say, once `GetStandardFile` and `ConsoleHandleIsWritable` of `ConsolePal.Windows.cs` are counted. When `Console.Out` is created on a handle that is 0 or `INVALID_HANDLE_VALUE`, or on which a `WriteFile` of zero bytes fails, it is `TextWriter.Null`, and every later write is dropped without an error. `Console.In` likewise reads from `Stream.Null` when the handle is 0 or `INVALID_HANDLE_VALUE`.
- Writing: 232 and 233 are ignored. A file opened only for reading as standard output: **no exception, nothing written, and the program ends normally**, because `Console.Out` is `TextWriter.Null`; seen with errors 5, 6, 232 and 233 at the start. Errors 5 and 6 throw only when the handle breaks after `Console.Out` exists: an `IOException` 0x80070006 after `CloseHandle` or `FreeConsole`, or an `UnauthorizedAccessException` 0x80070005 when the closed handle's value was reused. The branch for 109 is not verified, because nothing produced 109.
- Reading: 109 and 232 are the end of the input (`Console.Read()` returns -1), also for the empty non-blocking pipe. A disconnected named pipe (233) throws an `IOException` 0x800700E9. A file opened only for writing (5) throws an `UnauthorizedAccessException` 0x80070005. A handle of 0 or -1 gives `Stream.Null`, so -1 without an exception. A dangling handle that is not null throws an `IOException` 0x80070006.
- An unhandled exception ends .NET on Windows with 0xE0434352, not 134.
- Not measured: 109 on a write, a console window that is closed, a full disk, errors on standard error, interactive console input, text mode, `/MD`, ARM64 and other versions of Windows. cmd rejects `1>&-` and `0<&-`; Git Bash, the launcher and the programs themselves covered those. The .NET runs in which the program closes its own handle are not deterministic, because Windows reuses the handle's value.

### What follows for the part for Windows (decided on 2026-12-22)
- A closed pipe must be recognized by `_doserrno` 232 or 233, and 109 to follow .NET's source. `_read` already returns 0 for a pipe whose writer is gone; 232 on reading is also the end of the input there, as on .NET.
- The plan's Windows test "a file opened only for reading as standard output, against .NET" assumed that .NET throws. It does not: .NET writes nothing and ends normally. A native program that ends with `cannot write the output` and 134 there would fail where .NET does not. ADR-0007 allows that, as for characters outside of ASCII, but it would also fail every program started without a standard output, for example detached, where .NET runs normally.
- On reading, the C runtime gives -1, `EBADF` and 6 both for a null or invalid handle, where .NET reads the end of the input, and for a dangling handle, where .NET throws. Telling them apart needs `GetStdHandle`.
- A file opened only for writing as standard input fails on both sides; the native program should end with `cannot read the input` and 134.
- Proposal of this session, which the owner chose on 2026-12-22: do what .NET does where it decides before the first write or read. Before the first write to a handle, `GetStdHandle` and a `WriteFile` of zero bytes; if the handle is 0 or `INVALID_HANDLE_VALUE` or that write fails, drop all output to it, as `TextWriter.Null` does. Before the first read, a handle of 0 or `INVALID_HANDLE_VALUE` is the end of the input. After that, ignore 109, 232 and 233 when writing, read 0, 109 and 232 as the end of the input, and fail on every other error. This needs `GetStdHandle` and `WriteFile` of kernel32 in Windows programs that read or write; the gate already allows kernel32, and checks no list of its functions. The simpler alternative is the plan as written: fail on every error but a closed pipe, which differs from .NET for programs without a usable standard handle.

On Linux .NET has no such check: with standard output opened only for reading, or standard input opened only for writing, .NET 10.0.12 throws an `UnauthorizedAccessException` and ends with 134, and the native program of faa675e at O0 and O3 writes the same bytes, then its message, and ends with 134 (measured on the cloud VM, and now two cases of the tests).

## Implementation on Windows (2026-12-22)
On the same branch, after the part for Linux, at the owner's choice. This container has no Windows and no MSVC; the owner's Windows session ran the suite (see "Run on Windows").

### What exists
- `safesharp_output_usable`, in `LlvmRuntime.Windows.cs`, decides once, at the first call of `safesharp_write_bytes`, whether the program writes its output: `GetStdHandle(STD_OUTPUT_HANDLE)` must be neither 0 nor `INVALID_HANDLE_VALUE`, and a `WriteFile` of zero bytes to it must succeed, as in .NET's `GetStandardFile` and `ConsoleHandleIsWritable`. Otherwise all output is dropped. .NET decides when `Console.Out` is created, at its first use; a SafeSharp program cannot change its handles in between.
- `safesharp_input_usable` decides once, at the first read that needs data, whether there is a standard input handle; without one, every read is the end of the input.
- `safesharp_write_bytes` makes one `_write` of each piece, as .NET makes one `WriteFile` of each of its pieces. If `_write` fails, it reads `_doserrno` with `_get_doserrno`: 109, 232 and 233 end the call without a message, and later writes are tried again; every other code ends the program with `cannot write the output` and 134. A count larger than asked is accepted, as on .NET. A smaller count, also 0, ends the program the same way; see "Deviation from .NET". An empty piece is not written, but it still decides about the output, as `Console.Write("")` creates `Console.Out`.
- `safesharp_read_input` reads the end of the input when `_read` returns 0 or fails with 109 or 232, and ends the program with `cannot read the input` and 134 after every other failure.
- `safesharp_fail` is unchanged: it writes the message once to standard error and ignores the result.
- New declarations, only in programs that write or read: `GetStdHandle` and `WriteFile` of kernel32, and `_get_doserrno` of the C runtime. The executables already import kernel32 only; the C runtime uses both functions itself.

### Deviation from .NET
.NET ignores how many bytes `WriteFile` wrote, and goes on after a short write: `WriteFileNative` in `ConsolePal.Windows.cs` of .NET 10 has no loop and says "In some cases we have seen numBytesWritten returned that is twice count". The first version of this part (c2e3122) wrote the rest after a short write, which .NET does not; the independent review found it. The native program does not write in the same pieces as .NET: a line and its end are two pieces, and so are the sign and the digits of a negative number, where .NET writes one. After a short write it therefore cannot write the bytes that .NET writes, whether it writes the rest or drops it, and it fails instead, as the invariant of ADR-0015 allows (946f17e). A synchronous handle writes less than asked only as a non-blocking pipe (`PIPE_NOWAIT`) or a device with a time limit. The C runtime also turns a `WriteFile` that writes nothing into -1 with `_doserrno` 0, and returns 0 for a device when the first byte is Ctrl+Z (26); both end the program, where .NET goes on. None of this was measured on Windows.

### Checks done here
- Unit tests pin the whole text of every changed and new function, the declarations, and that a program that neither writes nor reads declares none of them.
- `WindowsRuntimeOnLinuxTests` runs the Windows module of six programs on Linux, with the triple and data layout of the Linux module, linked with a fake of `GetStdHandle`, `WriteFile`, `_get_doserrno`, `_write`, `_read` and `_setmode` with their Windows types, at O0 and O3. Its 27 scenarios cover a missing, invalid and refusing standard output, and that this is decided once; a missing and invalid standard input; `_doserrno` 109, 232 and 233 when writing and reading, 5, 6, 112 and 0; short, empty, zero and oversized writes; errors while writing the message; and the failure of division, which does not decide about the output. The calls are recorded and compared. It checks neither the calling convention nor the real C runtime. Before the change of 946f17e, only the scenario of a short write failed. Each of 20 mutations of the runtime made at least one scenario fail, between 1 and 22: no decision, an inverted decision, each of the three decisions not kept, 232 and 233 swapped or mixed up when reading and writing, all errors ignored when reading or writing, short writes accepted, larger counts refused, the wrong device for input, `INVALID_HANDLE_VALUE` taken for a handle, writes of nothing ignored, no check of the input handle, `_write` of an empty piece, a read of 0 taken for an error, and a code of the system that is not read.
- Linux modules of all 297 accepted sources in `examples` and `tests/fixtures` are identical to those before, on c2e3122 and on 946f17e. Of the 297 Windows modules, the 109 that write (4 of them also read) changed, only in these functions, their globals and declarations; the other 188 are identical. All 297 pass `opt -passes=verify`, `opt default<O3>` and `llc` at O0 and O3 into COFF objects, which still call `GetStdHandle`, `WriteFile` and `_get_doserrno` at O3.

### Tests for Windows
- `WindowsRuntimeTests.Standard_handles_are_used_as_on_dotnet` starts .NET and the native program at O0 and O3 with `CreateProcessW`, `STARTF_USESTDHANDLES` and `DETACHED_PROCESS`: standard output a file opened only for reading, missing, or `INVALID_HANDLE_VALUE` (both write nothing and end with the program's status 7); standard input missing or `INVALID_HANDLE_VALUE` (both read -1); standard input a file opened only for writing (.NET throws an `UnauthorizedAccessException`; the native program writes the same bytes before, then its message, which the C runtime ends with `\r\n` on standard error, and ends with 134); and a control with a file and `NUL`. .NET runs in the host of the harness, which writes the type of an exception and ends with -1, because Windows records unhandled exceptions in its event log. The class runs alone, so that the child inherits no handles that other tests create at the same time; it still inherits the inheritable handles of the test process, which it does not use.
- `WindowsRuntimeTests.Writing_to_a_closed_pipe_is_ignored_as_on_dotnet`: the reader closes the pipe after the first line; both end with the program's status and no message. A program that does not end is stopped after the time limit.
- The existing text, fixture and failure tests exercise the new `write_bytes` in every program that writes.

### Run on Windows (reported, 2026-12-22)
The owner's Windows session ran `dotnet test SafeSharp.slnx` in a clean worktree at 5b92f13, on Windows 11 Pro 10.0.26300 x64 with SDK 10.0.401; this session did not observe it. Unit: 582 passed. Integration: 1,215 passed, 0 failed, 83 skipped, all skipped as Linux only. All 8 `WindowsRuntimeTests` ran and passed, so .NET and the native program at O0 and O3, linked with the static C runtime, agreed in every case above, also with the message ending in `\r\n` and .NET in the host. `_get_doserrno`, `GetStdHandle` and `WriteFile` link with `libcmt.lib`, and `GateTests`, which builds 12 examples, most of which write, passed: they still import only `KERNEL32.DLL`. One test more ran than predicted: `WindowsRuntimeOnLinuxTests.The_fake_replaces_exactly_what_the_module_declares` needs no Linux.

5b92f13 also ran on Windows merged with `main` and with step 6 of ADR-0015, as the trial merge 44552f0, whose code is that of `main` after the merges of steps 5 and 6. The session that made the merges, which is also the owner's Windows session that ran 5b92f13 above, observed that run: all 8 `WindowsRuntimeTests` passed (STATUS.md, "The merge of steps 5 and 6 into main").

### Known gaps
- A standard handle of a type that the C runtime does not recognize: the C runtime then stores -2 for the descriptor, while `GetStdHandle` returns the handle. If that handle accepts the write of zero bytes, `_write` fails with 6 and the program fails, where .NET writes. Not measured.
- Short writes and writes of nothing end the program, where .NET goes on; see "Deviation from .NET".
- Where an error stops a piece, the bytes written before it can differ from those of .NET, because the pieces differ. This was so before ADR-0019, and matters only for errors other than a closed pipe, after which both end.
- Covered only by the fake system on Linux, not on Windows: a disconnected named pipe (233 when writing is ignored, when reading it fails), an empty non-blocking named pipe (232 when reading is the end), a handle that breaks after the first write, and a full disk.

### Independent review of the part for Windows
A separate agent reviewed c2e3122 against the sources of .NET 10 (`ConsolePal.Windows.cs`, `Console.cs`) and a mirror of the sources of the Universal C runtime; learn.microsoft.com was not reachable from it. Nothing was run on Windows. It found no error in the IR: types and calling convention match the x64 signatures of `GetStdHandle`, `WriteFile` and `_get_doserrno` (`unsigned long` has 32 bits); the probe matches `ConsoleHandleIsWritable`; `Console.Out` and `Console.In` are created at their first use, which is when the native program decides; .NET treats 233 as an error when reading; `_get_doserrno` is defined in the object of the C runtime that `_write` already uses, and every failure of `_write` and `_read` in binary mode sets `_doserrno`, so no stale 232 can be ignored. All Linux modules were identical and all Windows modules verified. Its findings, and what was done:
- Blocker: `WindowsRuntimeTests` expected `\n` at the end of the message on standard error, which the C runtime writes as `\r\n`. Fixed.
- .NET does not write the rest after a short write, and goes on after a write of nothing. The native program now fails on both; see "Deviation from .NET".
- By reading its cases, `WindowsRuntimeTests` would not catch 10 of the 20 mutations of the runtime in the report, among them a decision that is not kept, 233 when reading, and errors after a successful decision. Only the unit test, which pins the text, caught them all. Its fake system on Linux became `WindowsRuntimeOnLinuxTests`.
- The closed-pipe test could wait without a limit. Fixed.
- A handle of a type that the C runtime does not recognize (in "Known gaps"); .NET ended with an unhandled exception in one case, which Windows records in its event log (it now runs in the host of the harness); the child also inherits the handles of the test process (now documented); and the stale documents, which are corrected.

## Alternatives
- Keep ignoring the errors (ADR-0011): simpler, but the native program then does something that .NET never does, without a message.
- Do exactly what .NET does after `poll` fails, and after a `write` of 0 bytes: write again. Both can repeat forever. A failure ends the program instead.
- Fail on a closed pipe as well: closed pipes are normal, for example `program | head -1`, and .NET ignores them.

## Consequences
- The Windows module of every program that reads or writes changes on purpose. The comparison of the Windows modules with those of the earlier compiler then has to accept exactly the changed runtime functions, and the full suite has to run on Windows.
- Programs that read or write need the error number of the system on Windows, which they do not read today.
- The scenarios of `LinuxRuntimeTests` that now end a write or return -1 become failures.

## Invariants
- A native program never goes on after an error of reading or writing, except for a closed pipe and the cases that .NET repeats.
- A failure caused by an error of writing to the standard output still writes its message to the standard error, if that can be written.

## Test coverage
Linux: implemented as planned, see "Implementation on Linux". Windows: implemented as decided on 2026-12-22, checked on Linux with a fake system and run on Windows (reported), see "Implementation on Windows"; the planned test of a file opened only for reading as standard output now expects that both write nothing. The plan:
- Linux, the real system: standard output `/dev/full` and closed; standard input a directory, and empty and non-blocking. .NET and the native program at O0 and O3 write the same bytes before the failure; then .NET throws an `IOException` and the native program writes its message and ends with 134. Writing to a closed pipe stays ignored.
- Linux, the fake system of `LinuxRuntimeTests`: every result of `write`, `read` and `poll`, with the new outcomes.
- Windows: a file opened only for reading as standard output, and only for writing as standard input, against .NET; a closed pipe stays ignored. Run by a Windows session.
- Unit tests of the runtime's text for both targets.

## Open questions
- Answered by the measurements on Windows above: which codes the static C runtime leaves (`_doserrno` 232 and 233 for a closed pipe; `_read` returns 0 when the writer is gone), and whether .NET on Windows behaves as its sources say (yes, counting `ConsoleHandleIsWritable`).
- Decided on 2026-12-22 by the owner: the part for Windows treats a standard handle that .NET replaces with `TextWriter.Null` or `Stream.Null` as .NET does.
- Answered by the Windows run of 5b92f13 (reported): the native program as implemented behaves as .NET in every case of `WindowsRuntimeTests`. Cases that only the fake system covers stay untested on Windows.
- Decided on 2026-12-23 ([ADR-0029](ADR-0029-decisions-and-direction.md), 2.13): a short write on Windows stays a failure. Going on would drop output without a word. The question was: whether a short write on Windows should stay a failure, as 946f17e made it, although .NET goes on (see "Deviation from .NET"). The record of the random tests of step 9 of ADR-0015 asks it: `docs/reviews/adr-0015-step9-random-tests.md`, merged into `main` with step 9 on 2026-12-22.
