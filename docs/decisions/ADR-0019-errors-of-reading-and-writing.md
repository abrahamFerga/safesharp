# ADR-0019: Errors of reading and writing are failures

Status: accepted by the owner on 2026-12-21, as a plan. It is implemented after step 5 of [ADR-0015](ADR-0015-linux-x64-target.md). Until then the rule of [ADR-0011](ADR-0011-text-and-console.md) stays in force. The part for Windows is decided only in its goal: how the runtime tells a closed pipe from other errors there must be measured on Windows first (see "Open questions"). The number skips 0016 to 0018, which branches that are not merged yet use.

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
| Every other error of writing, also a `write` that writes nothing and a `poll` that fails other than with `EINTR` | `safesharp: cannot write the output`, status 134 |
| Reading from a closed pipe on Windows: `ERROR_NO_DATA` or `ERROR_BROKEN_PIPE` | The end of the input, as now |
| Every other error of reading, also `EAGAIN` | `safesharp: cannot read the input`, status 134 |
| `EINTR` on Linux | Repeated, as now |
| `EAGAIN` when writing on Linux | Waits with `poll` and writes again, as now |
| An error while writing the message of a failure | Ignored; the program still ends with 134. Nothing could report it. |

- The bytes written before the failing call stay written. .NET writes them as well, because `Console.Out` flushes after every call, and neither side has a buffer of its own.
- The two messages join the list of ADR-0007 and `docs/diagnostics.md`. On .NET the same programs end with an unhandled `IOException`; the tests compare that, as they compare other failures.
- The runtime changes on both targets, in the functions for writing, reading and failing only. On Linux they are in `LlvmRuntime.Linux.cs`. On Windows it is one small change in `LlvmRuntime.cs`, which branches for M7 and M8 also change.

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
Planned:
- Linux, the real system: standard output `/dev/full` and closed; standard input a directory, and empty and non-blocking. .NET and the native program at O0 and O3 write the same bytes before the failure; then .NET throws an `IOException` and the native program writes its message and ends with 134. Writing to a closed pipe stays ignored.
- Linux, the fake system of `LinuxRuntimeTests`: every result of `write`, `read` and `poll`, with the new outcomes.
- Windows: a file opened only for reading as standard output, and only for writing as standard input, against .NET; a closed pipe stays ignored. Run by a Windows session.
- Unit tests of the runtime's text for both targets.

## Open questions
- On Windows, which error codes the static C runtime leaves after `_write` and `_read` fail, for example in `_doserrno`, and whether `_read` already returns 0 for a closed pipe. The runtime cannot choose the codes that it ignores before this is measured.
- Whether .NET on Windows behaves as its sources say, for each case above.
