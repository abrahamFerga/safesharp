# ADR-0010: Recursion and running out of stack

Status: accepted on 2026-12-17, under the authority that the owner delegated on 2026-12-16. Implements M5. Replaces the rule against recursion in [ADR-0003](ADR-0003-observable-semantics.md).

## Context
ADR-0003 rejected recursion, because .NET and native programs run out of stack at different depths. Parsers, tree algorithms and divide-and-conquer need it.

## Decision
- Methods can call themselves, directly or through others. SS102 is no longer used.
- Running out of stack is outside of the equivalence contract, like running out of memory. How deep a program can recurse depends on the target, the optimization level and the size of the parameters and locals.
- A native program has a stack of 64 MB. If it needs more, Windows ends it with status 0xC00000FD, without a message, see "The end of the stack on Windows". .NET also ends the process, and no C# program can catch that.
- On Linux x64 ([ADR-0015](ADR-0015-linux-x64-target.md)) the program runs on a thread with a stack of 64 MiB and a guard area of 64 KiB, whatever `ulimit -s` says. If it needs more, SIGSEGV ends it without a message, status 139.
- This never corrupts memory. The operating system protects the page after the stack, and LLVM touches the pages of a large frame in order, so a call cannot skip that page.
- LLVM can turn a recursion into a loop. An unlimited recursion can then run forever instead of failing.

## The end of the stack on Windows
Added on 2026-12-23 for WP-16. `StackTests.Unlimited_recursion_ends_the_program` ended with 0xC0000005 instead of 0xC00000FD, at O0 and O3 together, in two of twelve Windows jobs of CI.

**The mechanism.** Windows raises the overflow when a program touches the last pages of its stack, and handles it on the same stack, on what is left there. If that is too little, the handling itself ends with an access violation, and that becomes the exit status. No code of the SafeSharp program runs after the overflow in either case.

**Decision.** `main` of a Windows program first calls `SetThreadStackGuarantee` with 20,480 bytes (`LlvmRuntime.KeepStackForOverflow`). If Windows refuses, the program runs as before, without a message; tried with a size larger than the stack, which left as much as no call. Linux does not need this: SIGSEGV ends the program without using its stack.

**The size.** All numbers are from one laptop: Windows 11 10.0.26300, Ryzen 9 9955HX with AVX-512. "Left" is the space between the stack pointer and the lowest page of the stack, which no program can use.

| What handling the overflow needs there | Bytes |
| --- | --- |
| Crash dialogs turned off by the parent process (`SEM_NOGPFAULTERRORBOX`) | 7,680 |
| Default error mode | 9,600 to 9,648 |
| Default error mode, on a machine that traces the loader (emulated) | up to 11,704 |

| Left at the overflow, 60 runs each | Without the call | 16,384 bytes | 20,480 bytes |
| --- | --- | --- | --- |
| Small frames (`rec`), O0 and O3 | 12,160 to 12,288 | 20,352 to 20,480 | 24,448 to 24,576 |
| Frames just under one page (four programs, O0 or O3) | 8,240 to 12,288 | 16,480 to 20,480 | 20,544 to 24,576 |

At least the guaranteed size is left, whatever the frame is: one without a stack probe moves the stack pointer by less than a page. 20,480 bytes are 1.7 times the largest need measured. The two runners of CI needed more than the 12,160 bytes that the program leaves without the call, if this is their cause; how much more is not known, so 16,384 seemed too close. Rust 1.92.0 keeps the same 20,480 bytes (`stack_overflow.rs` of its standard library).

**The effect.** Default error mode, in a debugger that hides itself and stops the program before it reports a crash, 60 runs of each program:

| Programs | 0xC0000005 without the call | With the call |
| --- | --- | --- |
| Small frames, O0 and O3 | 0 of 120 | 0 of 120 |
| Six programs with frames just under one page | 130 of 360 | 0 of 360 |
| Frames of 8 KB to 127 KB, two programs at O0 and O3 | 0 of 240 | 0 of 240 |

The first exception was always the overflow, so no frame jumped over the guard pages, also not one that is larger than what Windows keeps.

**The cost.** 12 KB less of the 64 MB can be used: a recursion with 304 bytes for each level at O0 reached 220,652 levels instead of 220,693. The process has 12 KB more of committed memory (median of 20 runs). The time from start to end did not change measurably (5.2 ms, median of 300 runs). Every Windows program now has this call; `SetThreadStackGuarantee` is a function of kernel32, which every program imports already.

**Failing with almost no stack left.** A program that fails with a message, such as `index out of range`, in the last few KB of its stack can overflow inside `_exit`, after the message. Windows can catch that overflow, and the C runtime then goes on and can touch an invalid address. The review of this change measured it with a recursion that fails at a depth read from its input, 400 runs over about 6 KB on each side of the deepest level that works, crash dialogs off: 16 runs at O0 and 15 at O3 ended with 0xC0000005 after the message, and 15 and 21 without the call. In each case, 107 to 118 more ended with 0xC00000FD instead of 134. More stack for the overflow does not change this. The message is right, only the status is not, and unlimited recursions that write, allocate or read at each level ended with 0xC00000FD in every run.

**Still open.** The two failures of CI were never reproduced. The program that failed there keeps its status on the laptop also without the call, so this explains them only if handling the overflow needs more stack on those runners. `StackTests` must still pass 50 times in a row on the Windows runner.

## Alternatives
- Counting the depth in every call and failing with a message: a predictable limit, but it costs time in every call and would still be a different depth than on .NET.
- A handler that writes a message when the stack is exhausted: possible later. On Windows the status already tells the reason; on Linux, SIGSEGV also stands for other invalid accesses.

## Consequences
- A program that works on .NET also works natively at similar depths: the main thread of .NET has 1.5 MB by default, and unoptimized native frames are larger than those of .NET, but far from forty times.

## Invariants
- A program that runs out of stack ends without executing any more of its own code. The C runtime that is linked into it can still run, see "Failing with almost no stack left".

## Test coverage
`StackTests`: recursion 4,000 levels deep compared with .NET, 50,000 levels natively, and unlimited recursion with small frames, with frames just under one page, with frames of two pages or more and with frames larger than what Windows keeps for the overflow, at O0 and O3. These depend on the error mode of the process that runs the tests: with crash dialogs turned off, they also pass without the call. `Windows_keeps_stack_for_handling_the_overflow` does not: its program ends itself at the overflow and returns how much is left, which must be more than 20,480 bytes. `LlvmEmitterTests` checks the call, and that Linux modules do not have it. Recursive fixtures in `tests/fixtures/differential/m5`.

## Open questions
Looked at again on 2026-12-23 ([ADR-0029](ADR-0029-decisions-and-direction.md), section 3): no message before v0.1 (2.21).

- Whether a message should explain the failure.
- What made two CI runners end with 0xC0000005, see "The end of the stack on Windows".
