# ADR-0003: Observable semantics and their limits in M1

Status: accepted on 2026-12-17, under the authority that the owner delegated on 2026-12-16.

## Context
"Same behavior" needs a precise meaning before it can be tested. M1 has no output, heap, exceptions or trapping operations.

## Decision
- The observable result of a program is its process exit status, or the fact that it does not terminate.
- On Windows the exit status is the full 32-bit `int`, for .NET and for native code. Linux would truncate it to 8 bits, so fixtures check values inside the program and return small codes. `negative_exit_code` is the exception and is Windows-only. Random programs write their result and compare all 32 bits through the output (ADR-0015, step 8).
- `+`, `-`, `*` and unary `-` wrap. They are emitted without `nsw` or `nuw`.
- Operands, arguments and assigned values are evaluated left to right. Lowering copies each variable read to a temporary at its evaluation point.
- `&&` and `||` become control flow. Constant operands are folded using the value computed by Roslyn. Comparison with a constant `bool` branches on the other operand, because C# definite assignment also looks through it.
- Infinite loops without side effects are valid C#. No function is marked `mustprogress` or `willreturn`.
- Recursion, direct or mutual, is rejected (SS102). .NET and native code would exhaust the stack at different depths and fail differently, and that behavior is not specified yet.

## Alternatives
- Allowing recursion with unspecified stack overflow: rejected; it would make accepted programs diverge.
- Adding `Console.WriteLine(int)` now for output: deferred; it needs a culture and newline contract.

## Consequences
- Stack use is bounded by the longest call chain. Executables reserve 64 MB of stack, because unoptimized frames are larger than those of .NET. A sufficiently large non-recursive program could still exhaust it; stack probes turn that into a process crash, not memory corruption.
- Execution time and memory use are outside the contract.

## Invariants
- MIR verification proves definite initialization of every read and the absence of recursion independently of Roslyn.
- A method whose end is reachable in MIR but not in C# is an internal error, never a default return value.

## Test coverage
Fixtures `wraparound`, `comparisons`, `evaluation_order`, `short_circuit`, `short_circuit_guards_nontermination`, `constant_conditions`, `definite_assignment_constant_comparison`, `large_frame`; `CliTests.Infinite_loops_are_preserved`; `RandomProgramTests`.

## Open questions
Looked at again on 2026-12-23 ([ADR-0029](ADR-0029-decisions-and-direction.md), section 3): all three were answered by ADR-0011, ADR-0010, ADR-0007 and ADR-0008.

- The output facility for later milestones.
- A stack-depth contract that would allow recursion.
- Trap behavior for division, required before `/` and `%` are accepted.

## Changes since M1
- The observable result of a program is also what it writes to standard output, see [ADR-0011](ADR-0011-text-and-console.md).
- Recursion is accepted, see [ADR-0010](ADR-0010-recursion.md). MIR verification no longer proves its absence, and stack use has no bound.
- [ADR-0007](ADR-0007-arrays.md) and [ADR-0008](ADR-0008-values-and-control-flow.md) define how failing operations end a program.
