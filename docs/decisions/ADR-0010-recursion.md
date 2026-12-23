# ADR-0010: Recursion and running out of stack

Status: accepted on 2026-12-17, under the authority that the owner delegated on 2026-12-16. Implements M5. Replaces the rule against recursion in [ADR-0003](ADR-0003-observable-semantics.md).

## Context
ADR-0003 rejected recursion, because .NET and native programs run out of stack at different depths. Parsers, tree algorithms and divide-and-conquer need it.

## Decision
- Methods can call themselves, directly or through others. SS102 is no longer used.
- Running out of stack is outside of the equivalence contract, like running out of memory. How deep a program can recurse depends on the target, the optimization level and the size of the parameters and locals.
- A native program has a stack of 64 MB. If it needs more, Windows ends it with status 0xC00000FD, without a message. .NET also ends the process, and no C# program can catch that.
- On Linux x64 ([ADR-0015](ADR-0015-linux-x64-target.md)) the program runs on a thread with a stack of 64 MiB and a guard area of 64 KiB, whatever `ulimit -s` says. If it needs more, SIGSEGV ends it without a message, status 139.
- This never corrupts memory. The operating system protects the page after the stack, and LLVM touches the pages of a large frame in order, so a call cannot skip that page.
- LLVM can turn a recursion into a loop. An unlimited recursion can then run forever instead of failing.

## Alternatives
- Counting the depth in every call and failing with a message: a predictable limit, but it costs time in every call and would still be a different depth than on .NET.
- A handler that writes a message when the stack is exhausted: possible later. The status already tells the reason.

## Consequences
- A program that works on .NET also works natively at similar depths: the main thread of .NET has 1.5 MB by default, and unoptimized native frames are larger than those of .NET, but far from forty times.

## Invariants
- A program that runs out of stack ends without executing any more of its code.

## Test coverage
`StackTests`: recursion 4,000 levels deep compared with .NET, 50,000 levels natively, and unlimited recursion with small frames and with frames of two pages or more, at O0 and O3. Recursive fixtures in `tests/fixtures/differential/m5`.

## Open questions
Looked at again on 2026-12-23 ([ADR-0029](ADR-0029-decisions-and-direction.md), section 3): no message before v0.1 (2.21).

- Whether a message should explain the failure.
