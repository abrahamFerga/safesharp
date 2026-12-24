# ADR-0040: One system call for each `Console.Write`

Status: accepted on 2026-12-24 by the session that implements WP-10, under the authority of [ADR-0029](ADR-0029-decisions-and-direction.md). It departs from the text of WP-10 in docs/DIRECTION.md, which plans a buffer for the whole program; the owner can reverse it. Changes [ADR-0011](ADR-0011-text-and-console.md), "The native program writes directly, without a buffer".

## Context
A native program made one system call for each part of an interpolated string and one for the line end. .NET collects the text of one call of `Console.Write` or `WriteLine` and writes it before the call returns (`AutoFlush`), in pieces of up to 256 bytes.

WP-10 plans to write only when a buffer is full, before input is read, before a failure and at the end. Such a program loses what is in the buffer if it ends without knowing: when it runs out of stack, or when a signal or another program ends it. .NET has written that text already. It would also hold back the progress that a long calculation reports.

## Decision
- The bytes of one statement that writes, together with a line end that belongs to it, are collected in a buffer of 4,096 bytes and written at its end, or earlier when the buffer is full.
- The buffer is empty whenever the program does anything else: evaluates the next operands, reads, fails or ends. So what was written before a failure, a crash or a pause is what .NET has written.
- Half of a surrogate pair that waits for the other one is not in the buffer ([ADR-0031](ADR-0031-environment-contract.md)).

## Measured
2,000,000 times `Console.WriteLine($"item {i}: {i % 7 == 0} {'x'}")` into a file, cloud VM, 3 runs each, not a quiet computer:

| | Seconds |
| --- | --- |
| Before | 3.4 to 4.0 |
| Now | 0.59 to 0.69 |
| .NET 11 (JIT) | 0.97 to 1.12 |

## Alternatives
- The buffer for the whole program, as planned: fewer system calls, and faster than this for many small writes. It changes what a crash leaves behind. A program that needs it can build its text in a `StringBuilder` and write it once, as the flagship does.
- The same, but only if the output is not a terminal, as the C library does: the loss after a crash stays, and only for files and pipes, where it is hardest to notice.

## Test coverage
`LinuxRuntimeTests` compares the sizes of the system calls, `TextTests` writes texts of every length around the size of the buffer, and `StackTests` and the failing fixtures compare the output before a crash or failure.
