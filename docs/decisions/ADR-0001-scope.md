# ADR-0001: Scope and compilation contract

Status: accepted on 2026-12-17, under the authority that the owner delegated on 2026-12-16.

## Context
SafeSharp compiles a strict subset of standard C# to native code. The same source must also build with the official C# compiler. The specification (docs/01) leaves some M1 boundaries open.

## Decision
- The compiler is written in C# and runs on .NET. Native output contains no CLR, JIT, tracing GC or managed metadata.
- Roslyn decides what is valid C#. SafeSharp only removes programs from that set; it never adds or reinterprets syntax.
- M1 accepts one file with one `static class Program`, an entry point `static int Main()`, and non-recursive static methods over `int`, `bool` and `void`. The exact allowlist is in `SubsetSyntaxValidator` and `SubsetOperationValidator`.
- Assignment is accepted as an expression (`a = b = 9`, `x + (x = 5)`), because M1 lists expressions and assignments and it makes evaluation order and short circuit directly testable.
- These are rejected although they would be easy to add, because docs/01 does not list them for M1: `break`, `continue`, `for`, `do`, `++`, `+=`, `?:`, `&`, `|`, `^`, `const` locals, expression-bodied methods, qualified calls (`Program.F()`), named arguments, empty statements.
- Source files must be valid UTF-8, or UTF-16 with a byte order mark. The official compiler falls back to the machine's ANSI code page for other bytes, which makes the program depend on the machine; SafeSharp rejects them (SS002). Malformed UTF-16 is decoded exactly as the official compiler does, with replacement characters.
- "Accepted by the official compiler" includes errors that Roslyn reports only while emitting, so the frontend also emits to a null stream.
- Syntax trees deeper than 250 levels are rejected (SS103). Every program that SafeSharp accepts must also be accepted by the official compiler, which is limited by its stack: beyond some depth it rejects the program (CS8078) or crashes. On an idle machine that happens between 1,200 and 10,000 levels, depending on the construct. On a busy machine, `dotnet build` sometimes gave up at half of that, and once at 500 levels. A sum of 250 terms and a chain of 125 `else if` branches reach the limit.
- The depth can only be checked after parsing, and Roslyn's parser is recursive without a limit in some constructs, most of them outside the subset. Inputs with tens of thousands of nested brackets, type arguments or interpolated strings can therefore end SafeSharp with a stack overflow instead of a diagnostic. No output is written. The official compiler overflows on the same inputs at about a tenth of that depth.
- Preprocessor directives, including `#pragma` and `#nullable`, and all attributes are rejected instead of ignored.

## Alternatives
- Accepting a wider scalar subset now: rejected; each construct needs its own tests first.
- Ignoring attributes or pragmas with no effect on native code: rejected; silently ignoring input contradicts fail-closed behavior.

## Consequences
Many ordinary C# programs are rejected. Every rejection names the construct and its location.

## Invariants
- Accepted sources compile unchanged with the managed compiler options in ADR-0002.
- Unreachable code and constant expressions are checked like any other code. Ownership and loan errors (SS200, SS201, SS202, SS204, SS207, SS208) are the exception: they need a path that reaches the code, see ADR-0005.
- Two allowlists must both accept a program before lowering: one over syntax nodes and tokens, one over method signatures and bound operations. Each is tested on its own.

## Test coverage
`tests/fixtures/negative/m1` (each source is also given to the official compiler, and each SS100 fixture names the construct that must be reported), `tests/fixtures/differential/m1`, `SubsetOperationValidatorTests`, `FrontendTests`, `ReviewRegressionTests`.

## Open questions
Looked at again on 2026-12-23 ([ADR-0029](ADR-0029-decisions-and-direction.md), section 3): from now on docs/DIRECTION.md says what comes next.

- Which rejected constructs should enter M1.x, and in what order.

## Changes since M1
- M5 accepts most of the constructs that this decision rejected. [ADR-0008](ADR-0008-values-and-control-flow.md) to [ADR-0013](ADR-0013-generics.md) describe the language now. The contract, the limit of 250 levels and the invariants still apply.
- On 2026-12-18 the owner chose the MIT license for this repository ([LICENSE](../../LICENSE)).
